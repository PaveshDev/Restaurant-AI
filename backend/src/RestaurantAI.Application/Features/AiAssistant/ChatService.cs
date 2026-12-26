using RestaurantAI.Application.Interfaces;
using System.Text.RegularExpressions;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.AiAssistant;

public interface IChatService
{
    Task<PublicChatResponse> SendMessageAsync(
        string qrToken,
        PublicChatRequest request,
        CancellationToken cancellationToken = default);

    Task<PublicChatHistoryResponse> GetHistoryAsync(
        string qrToken,
        Guid conversationId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Orchestrates public QR AI menu chat: tenant/table validation, per-tenant quota checks,
/// retrieval, AI inference, deterministic allergen/dish safety guard, and usage logging.
/// Never stores or forwards customer PII.
/// </summary>
public sealed class ChatService : IChatService
{
    private const int MaxMessageLength = 500;
    private const int MaxTurnsPerConversation = 40;
    private const int HistoryWindowSize = 10;

    private readonly IQrTenantResolver _qrTenantResolver;
    private readonly ITenantContext _tenantContext;
    private readonly IMenuRetriever _menuRetriever;
    private readonly IMenuKnowledgeProvider _knowledgeProvider;
    private readonly IAiConversationRepository _conversationRepository;
    private readonly IAiUsageLogRepository _usageLogRepository;
    private readonly IAiAssistantClient _aiAssistantClient;

    public ChatService(
        IQrTenantResolver qrTenantResolver,
        ITenantContext tenantContext,
        IMenuRetriever menuRetriever,
        IMenuKnowledgeProvider knowledgeProvider,
        IAiConversationRepository conversationRepository,
        IAiUsageLogRepository usageLogRepository,
        IAiAssistantClient aiAssistantClient)
    {
        _qrTenantResolver = qrTenantResolver;
        _tenantContext = tenantContext;
        _menuRetriever = menuRetriever;
        _knowledgeProvider = knowledgeProvider;
        _conversationRepository = conversationRepository;
        _usageLogRepository = usageLogRepository;
        _aiAssistantClient = aiAssistantClient;
    }

    public async Task<PublicChatResponse> SendMessageAsync(
        string qrToken,
        PublicChatRequest request,
        CancellationToken cancellationToken = default)
    {
        var table = await ResolveAndScopeTableAsync(qrToken, cancellationToken);
        var sanitizedMessage = SanitizeMessage(request.Message);
        var utcNow = DateTime.UtcNow;

        var snapshot = await _knowledgeProvider.GetSnapshotAsync(
            table.TenantId,
            table.RestaurantId,
            table.BranchId,
            cancellationToken);

        sanitizedMessage = ProjectMenuQuestion(sanitizedMessage, snapshot);

        var conversation = await ResolveOrCreateConversationAsync(
            table,
            request.ConversationId,
            utcNow,
            cancellationToken);

        if (!snapshot.AiAssistantEnabled)
        {
            return new PublicChatResponse(
                conversation.Id,
                "The AI menu assistant is currently turned off for this restaurant. Please browse our full digital menu.",
                [],
                MenuSafetyGuard.DefaultDisclaimer,
                NeedsServerConfirmation: false,
                FallbackToMenu: true);
        }

        var recentHistory = await _conversationRepository.GetRecentMessagesAsync(
            conversation.Id,
            HistoryWindowSize,
            cancellationToken);

        var historyTurns = recentHistory
            .Select(m => new AiChatTurnDto(m.Role == AIMessageRole.User ? "user" : "assistant",
                ProjectMenuQuestion(m.Content, snapshot)))
            .ToList();

        var usage = new AIUsageLog(table.TenantId, conversation.Id, "pending", 0, 0, 0, false, "incomplete");
        var fallback = await _usageLogRepository.WithAdmissionLockAsync<PublicChatResponse?>(table.TenantId, async () =>
        {
            var existingCount = await _conversationRepository.GetMessageCountAsync(conversation.Id, cancellationToken);
            if (existingCount >= MaxTurnsPerConversation)
            {
                return new PublicChatResponse(
                    conversation.Id,
                    "This chat session has reached its message limit. Please browse our full digital menu or ask your server for assistance.",
                    [],
                    MenuSafetyGuard.DefaultDisclaimer,
                    NeedsServerConfirmation: false,
                    FallbackToMenu: true);
            }

            var utcTodayStart = utcNow.Date;
            var usedToday = await _usageLogRepository.CountRequestsSinceAsync(utcTodayStart, cancellationToken);
            if (usedToday >= snapshot.DailyAiMessageLimit)
            {
                await _usageLogRepository.AddAsync(
                    new AIUsageLog(table.TenantId, conversation.Id, "quota", 0, 0, 0, false, "daily_limit_exceeded"),
                    cancellationToken);
                await _usageLogRepository.SaveChangesAsync(cancellationToken);

                return new PublicChatResponse(
                    conversation.Id,
                    "Our AI menu assistant is busy right now. Please browse the full digital menu below or ask your server!",
                    [],
                    MenuSafetyGuard.DefaultDisclaimer,
                    NeedsServerConfirmation: false,
                    FallbackToMenu: true);
            }

            var userMessage = new AIMessage(table.TenantId, conversation.Id, AIMessageRole.User, sanitizedMessage);
            await _conversationRepository.AddMessageAsync(userMessage, cancellationToken);
            conversation.Touch(utcNow);
            await _usageLogRepository.AddAsync(usage, cancellationToken);
            await _conversationRepository.SaveChangesAsync(cancellationToken);

            return null;
        }, cancellationToken);
        if (fallback is not null)
            return fallback;

        snapshot = await _menuRetriever.RetrieveAsync(table.TenantId, table.RestaurantId,
            table.BranchId, sanitizedMessage, cancellationToken);
        AiAssistantChatResponse aiResult;
        try
        {
            aiResult = await _aiAssistantClient.SendMenuChatAsync(
                new AiAssistantChatRequest(
                    table.TenantId,
                    snapshot.RestaurantName,
                    snapshot.Currency,
                    sanitizedMessage,
                    historyTurns,
                    snapshot.Items,
                    snapshot.KnowledgeNotes),
                cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            aiResult = new AiAssistantChatResponse(string.Empty, [], true, "unknown", 0, 0, 0, false, "timeout");
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            aiResult = new AiAssistantChatResponse(string.Empty, [], true, "unknown", 0, 0, 0, false, "ai_service_unavailable");
        }

        if (!aiResult.Success)
        {
            usage.RecordOutcome(aiResult.ModelName, aiResult.InputTokens, aiResult.OutputTokens,
                aiResult.LatencyMs, false, aiResult.ErrorCategory ?? "ai_error");
            await _usageLogRepository.SaveChangesAsync(cancellationToken);

            return new PublicChatResponse(
                conversation.Id,
                "The AI menu assistant is temporarily unavailable. You can browse the full digital menu right below!",
                [],
                MenuSafetyGuard.DefaultDisclaimer,
                NeedsServerConfirmation: false,
                FallbackToMenu: true);
        }

        var guardResult = MenuSafetyGuard.Evaluate(
            aiResult.Reply,
            aiResult.ReferencedItemIds,
            aiResult.NeedsServerConfirmation,
            snapshot);

        var assistantMessage = new AIMessage(
            table.TenantId,
            conversation.Id,
            AIMessageRole.Assistant,
            guardResult.Reply,
            guardResult.Dishes.Select(d => d.Id).ToList(),
            guardResult.NeedsServerConfirmation);

        await _conversationRepository.AddMessageAsync(assistantMessage, cancellationToken);
        conversation.Touch(DateTime.UtcNow);
        usage.RecordOutcome(aiResult.ModelName, aiResult.InputTokens, aiResult.OutputTokens,
            aiResult.LatencyMs, !guardResult.GuardTriggered, guardResult.GuardReason);
        await _usageLogRepository.SaveChangesAsync(cancellationToken);

        return new PublicChatResponse(
            conversation.Id,
            guardResult.Reply,
            guardResult.Dishes,
            MenuSafetyGuard.DefaultDisclaimer,
            guardResult.NeedsServerConfirmation,
            FallbackToMenu: false);
    }

    public async Task<PublicChatHistoryResponse> GetHistoryAsync(
        string qrToken,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        var table = await ResolveAndScopeTableAsync(qrToken, cancellationToken);
        var conversation = await _conversationRepository.GetByIdForTableAsync(
                               conversationId,
                               table.TableId,
                               cancellationToken)
                           ?? throw new NotFoundException("Conversation not found.");

        var snapshot = await _knowledgeProvider.GetSnapshotAsync(
            table.TenantId,
            table.RestaurantId,
            table.BranchId,
            cancellationToken);

        var dishMap = snapshot.Items.ToDictionary(i => i.Id, MenuSafetyGuard.MapDish);
        var messages = await _conversationRepository.GetRecentMessagesAsync(
            conversation.Id,
            MaxTurnsPerConversation,
            cancellationToken);

        var mapped = messages.Select(m => new PublicChatHistoryMessageDto(
            m.Id,
            m.Role,
            m.Content,
            m.ReferencedMenuItemIds
                .Where(dishMap.ContainsKey)
                .Select(id => dishMap[id])
                .ToList(),
            m.NeedsServerConfirmation,
            m.CreatedAtUtc)).ToList();

        return new PublicChatHistoryResponse(
            conversation.Id,
            snapshot.AiAssistantEnabled,
            snapshot.AiGreeting,
            MenuSafetyGuard.DefaultDisclaimer,
            mapped);
    }

    private async Task<AIConversation> ResolveOrCreateConversationAsync(
        QrResolvedTable table,
        Guid? conversationId,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        if (conversationId.HasValue)
        {
            return await _conversationRepository.GetByIdForTableAsync(
                       conversationId.Value,
                       table.TableId,
                       cancellationToken)
                   ?? throw new NotFoundException("Conversation not found.");
        }

        var created = new AIConversation(
            table.TenantId,
            table.RestaurantId,
            table.BranchId,
            table.TableId,
            utcNow);
        await _conversationRepository.AddConversationAsync(created, cancellationToken);
        await _conversationRepository.SaveChangesAsync(cancellationToken);
        return created;
    }

    private async Task<QrResolvedTable> ResolveAndScopeTableAsync(string qrToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(qrToken))
            throw new NotFoundException("QR code is invalid or inactive.");

        var resolved = await _qrTenantResolver.ResolveByTokenAsync(qrToken.Trim(), cancellationToken)
                       ?? throw new NotFoundException("QR code is invalid or inactive.");

        _tenantContext.SetTenant(resolved.TenantId, resolved.RestaurantId);
        return resolved;
    }

    // Construct new text exclusively from restaurant-owned terms and fixed intents.
    // Blacklist redaction cannot reliably recognize arbitrary names or contacts.
    private static string ProjectMenuQuestion(string message, MenuKnowledgeSnapshotDto snapshot)
    {
        var words = Regex.Matches(message.ToLowerInvariant(), @"[\p{L}]+")
            .Select(match => match.Value).ToHashSet();
        var menuWords = snapshot.Items.SelectMany(item =>
            new[] { item.Name, item.CategoryName }.Concat(item.Ingredients.Select(i => i.Name)))
            .SelectMany(term => Regex.Matches(term.ToLowerInvariant(), @"[\p{L}]+").Select(match => match.Value));
        const string vocabulary = "gluten wheat celiac dairy milk lactose cheese egg eggs peanut peanuts tree nuts nut almond walnut cashew soy soybean fish shellfish shrimp crab lobster sesame tahini vegan vegetarian halal kosher allergy allergen ingredients ingredient contains spicy chicken beef";
        var terms = vocabulary.Split(' ').Concat(menuWords).Distinct().Where(words.Contains).ToArray();
        if (terms.Length == 0)
            return words.Overlaps(["menu", "dishes", "recommend", "options"]) ? "Menu options?" : "Please ask the server.";
        return "Menu options: " + string.Join(" ", terms) + "?";
    }

    private static string SanitizeMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            throw new DomainException("Message cannot be empty.");

        var cleaned = new string(message.Trim().Where(c => !char.IsControl(c) || c == '\n' || c == ' ').ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(cleaned))
            throw new DomainException("Message cannot be empty.");
        if (cleaned.Length > MaxMessageLength)
            throw new DomainException($"Message must be {MaxMessageLength} characters or fewer.");

        return cleaned;
    }
}
