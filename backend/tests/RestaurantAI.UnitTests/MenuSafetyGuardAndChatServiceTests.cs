using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Identity;

namespace RestaurantAI.UnitTests;

public sealed class MenuSafetyGuardAndChatServiceTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid RestaurantId = Guid.NewGuid();
    private static readonly Guid BranchId = Guid.NewGuid();
    private static readonly Guid TableId = Guid.NewGuid();
    private static readonly Guid ChickenVerifiedId = Guid.NewGuid();
    private static readonly Guid ChickenUnverifiedId = Guid.NewGuid();
    private static readonly Guid FriesMayContainId = Guid.NewGuid();

    [Fact]
    public void Guard_VerifiedDishWithoutAllergen_AllowsGlutenFreeClaim()
    {
        var snapshot = BuildSnapshot();

        var eval = MenuSafetyGuard.Evaluate(
            "Our Herb-Grilled Chicken is gluten-free.",
            [ChickenVerifiedId],
            false,
            snapshot);

        Assert.False(eval.GuardTriggered);
        Assert.False(eval.NeedsServerConfirmation);
        var dish = Assert.Single(eval.Dishes);
        Assert.Equal("Herb-Grilled Chicken", dish.Name);
        Assert.True(dish.AllergenInfoVerified);
    }

    [Fact]
    public void Guard_UnverifiedDish_RejectsGlutenFreeClaimWithSafeFallback()
    {
        var snapshot = BuildSnapshot();

        var eval = MenuSafetyGuard.Evaluate(
            "Yes, Crispy Chicken Bites are gluten-free!",
            [ChickenUnverifiedId],
            false,
            snapshot);

        Assert.True(eval.GuardTriggered);
        Assert.True(eval.NeedsServerConfirmation);
        Assert.Contains("cannot confirm", eval.Reply, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Guard_MayContainDish_RejectsGlutenFreeClaimAndRequiresServerConfirmation()
    {
        var snapshot = BuildSnapshot();

        var unsafeClaim = MenuSafetyGuard.Evaluate(
            "Hand-Cut Fries are gluten-free.",
            [FriesMayContainId],
            false,
            snapshot);

        Assert.True(unsafeClaim.GuardTriggered);
        Assert.True(unsafeClaim.NeedsServerConfirmation);

        var hedged = MenuSafetyGuard.Evaluate(
            "We cannot confirm Hand-Cut Fries are gluten-free because they may contain gluten. Please ask your server.",
            [FriesMayContainId],
            false,
            snapshot);

        Assert.False(hedged.GuardTriggered);
        Assert.True(hedged.NeedsServerConfirmation);
    }

    [Fact]
    public void Guard_ForbiddenAbsolutePhraseOrUnknownItemId_TriggersFallback()
    {
        var snapshot = BuildSnapshot();

        var absoluteEval = MenuSafetyGuard.Evaluate(
            "Herb-Grilled Chicken is 100% safe for you.",
            [ChickenVerifiedId],
            false,
            snapshot);
        Assert.True(absoluteEval.GuardTriggered);

        var unknownIdEval = MenuSafetyGuard.Evaluate(
            "Try our Secret Pasta!",
            [Guid.NewGuid()],
            false,
            snapshot);
        Assert.True(unknownIdEval.GuardTriggered);
        Assert.Empty(unknownIdEval.Dishes);
    }

    [Fact]
    public async Task ChatService_ProjectsPersonalDetailsOutOfStoredAndForwardedQuestion()
    {
        var harness = CreateChatHarness(BuildSnapshot());
        await harness.Service.SendMessageAsync(harness.Token, new PublicChatRequest(null,
            "I am Casey Jones, casey@example.org, +1 415 555 1234. Which chicken dishes?"));
        Assert.Equal("Menu options: chicken?", harness.AiClient.LastQuestion);
        Assert.Equal(harness.AiClient.LastQuestion,
            harness.ConvRepo.Messages.Single(m => m.Role == AIMessageRole.User).Content);
    }

    [Fact]
    public async Task ChatService_DailyLimitExceeded_ReturnsFallbackAndLogsUsage()
    {
        var snapshot = BuildSnapshot(dailyLimit: 2);
        var harness = CreateChatHarness(snapshot, existingTodayCount: 2);

        var response = await harness.Service.SendMessageAsync(
            harness.Token,
            new PublicChatRequest(null, "Do you have chicken dishes?"));

        Assert.True(response.FallbackToMenu);
        Assert.Equal(0, harness.AiClient.Calls);
        var log = Assert.Single(harness.UsageRepo.Logs);
        Assert.False(log.Success);
        Assert.Equal("daily_limit_exceeded", log.ErrorCategory);
    }

    [Fact]
    public async Task ChatService_AiDisabled_ReturnsFallbackWithoutCallingAiClient()
    {
        var snapshot = BuildSnapshot(aiEnabled: false);
        var harness = CreateChatHarness(snapshot);

        var response = await harness.Service.SendMessageAsync(
            harness.Token,
            new PublicChatRequest(null, "Any chicken dishes?"));

        Assert.True(response.FallbackToMenu);
        Assert.Equal(0, harness.AiClient.Calls);
    }

    [Fact]
    public async Task ChatService_AiFailure_ReturnsGracefulFallbackAndLogsFailure()
    {
        var snapshot = BuildSnapshot();
        var harness = CreateChatHarness(
            snapshot,
            aiResponse: new AiAssistantChatResponse(string.Empty, [], true, "gemini-2.5-flash", 0, 0, 120, false, "timeout"));

        var response = await harness.Service.SendMessageAsync(
            harness.Token,
            new PublicChatRequest(null, "Any chicken dishes?"));

        Assert.True(response.FallbackToMenu);
        var log = Assert.Single(harness.UsageRepo.Logs);
        Assert.False(log.Success);
        Assert.Equal("timeout", log.ErrorCategory);
    }

    [Fact]
    public async Task ChatService_ValidRequest_PersistsMessagesAndReturnsGroundedDishes()
    {
        var snapshot = BuildSnapshot();
        var harness = CreateChatHarness(
            snapshot,
            aiResponse: new AiAssistantChatResponse(
                "We have Herb-Grilled Chicken available.",
                [ChickenVerifiedId],
                false,
                "gemini-2.5-flash",
                120,
                45,
                210,
                true));

        var response = await harness.Service.SendMessageAsync(
            harness.Token,
            new PublicChatRequest(null, "Do you have chicken dishes?"));

        Assert.False(response.FallbackToMenu);
        Assert.Single(response.Dishes);
        Assert.Equal("Herb-Grilled Chicken", response.Dishes[0].Name);
        Assert.Equal(2, harness.ConvRepo.Messages.Count);
        var log = Assert.Single(harness.UsageRepo.Logs);
        Assert.True(log.Success);
        Assert.Equal(120, log.InputTokens);
        Assert.Equal(45, log.OutputTokens);
    }

    [Fact]
    public async Task ChatService_ForeignConversationId_ThrowsNotFoundException()
    {
        var snapshot = BuildSnapshot();
        var harness = CreateChatHarness(snapshot);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            harness.Service.GetHistoryAsync(harness.Token, Guid.NewGuid()));
    }

    private static MenuKnowledgeSnapshotDto BuildSnapshot(bool aiEnabled = true, int dailyLimit = 200)
    {
        var categoryId = Guid.NewGuid();
        var items = new List<MenuKnowledgeItemDto>
        {
            new(ChickenVerifiedId, categoryId, "Mains", "Herb-Grilled Chicken", "Grilled breast with herbs", 22.00m, "USD", null, true, true,
                [new("Chicken Breast", false)], []),
            new(ChickenUnverifiedId, categoryId, "Mains", "Crispy Chicken Bites", "Seasoned chicken bites", 14.00m, "USD", null, true, false,
                [new("Chicken", false)], []),
            new(FriesMayContainId, categoryId, "Sides", "Hand-Cut Fries", "Sea salt fries", 7.00m, "USD", null, true, true,
                [new("Potatoes", false)], [new(Allergen.Gluten, AllergenSeverity.MayContain, "Shared fryer")])
        };

        return new MenuKnowledgeSnapshotDto(
            TenantId,
            RestaurantId,
            "Olive & Vine",
            "USD",
            aiEnabled,
            "Welcome!",
            dailyLimit,
            items,
            [new(Guid.NewGuid(), "Shared Fryer", "Deep fryer is shared with breaded gluten items.")],
            DateTime.UtcNow);
    }

    private static ChatHarness CreateChatHarness(
        MenuKnowledgeSnapshotDto snapshot,
        int existingTodayCount = 0,
        AiAssistantChatResponse? aiResponse = null)
    {
        var token = "chat-test-token-123456";
        var resolved = new QrResolvedTable(
            TenantId, RestaurantId, BranchId, TableId, "Table 1",
            "Olive & Vine", "olive-vine", null, "Mediterranean", null,
            "Free Appetizer", 14, "USD", "UTC", "US", snapshot.AiAssistantEnabled, snapshot.AiGreeting);

        var provider = new FakeKnowledgeProvider(snapshot);
        var retriever = new FakeRetriever(provider);
        var convRepo = new InMemoryConversationRepository();
        var usageRepo = new InMemoryUsageLogRepository(existingTodayCount);
        var aiClient = new FakeAiClient(aiResponse ?? new AiAssistantChatResponse("Hello!", [], false, "gemini-2.5-flash", 10, 5, 50, true));

        var service = new ChatService(
            new FakeResolver(token, resolved),
            new TenantContext(),
            retriever,
            provider,
            convRepo,
            usageRepo,
            aiClient);

        return new ChatHarness(token, service, convRepo, usageRepo, aiClient);
    }

    private sealed record ChatHarness(
        string Token,
        ChatService Service,
        InMemoryConversationRepository ConvRepo,
        InMemoryUsageLogRepository UsageRepo,
        FakeAiClient AiClient);

    private sealed class FakeResolver(string token, QrResolvedTable resolved) : IQrTenantResolver
    {
        public Task<QrResolvedTable?> ResolveByTokenAsync(string qrToken, CancellationToken cancellationToken = default) =>
            Task.FromResult(qrToken == token ? resolved : null);
    }

    private sealed class FakeKnowledgeProvider(MenuKnowledgeSnapshotDto snapshot) : IMenuKnowledgeProvider
    {
        public Task<MenuKnowledgeSnapshotDto> GetSnapshotAsync(Guid tenantId, Guid restaurantId, Guid branchId, CancellationToken cancellationToken = default) =>
            Task.FromResult(snapshot);
        public void InvalidateTenant(Guid tenantId) { }
    }

    private sealed class FakeRetriever(IMenuKnowledgeProvider provider) : IMenuRetriever
    {
        public Task<MenuKnowledgeSnapshotDto> RetrieveAsync(Guid tenantId, Guid restaurantId, Guid branchId, string userQuery, CancellationToken cancellationToken = default) =>
            provider.GetSnapshotAsync(tenantId, restaurantId, branchId, cancellationToken);
    }

    private sealed class FakeAiClient(AiAssistantChatResponse response) : IAiAssistantClient
    {
        public int Calls { get; private set; }
        public string? LastQuestion { get; private set; }
        public Task<AiAssistantChatResponse> SendMenuChatAsync(AiAssistantChatRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastQuestion = request.UserMessage;
            return Task.FromResult(response);
        }
    }

    private sealed class InMemoryConversationRepository : IAiConversationRepository
    {
        public List<AIConversation> Conversations { get; } = [];
        public List<AIMessage> Messages { get; } = [];

        public Task<AIConversation?> GetByIdForTableAsync(Guid conversationId, Guid restaurantTableId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Conversations.FirstOrDefault(c => c.Id == conversationId && c.RestaurantTableId == restaurantTableId));

        public Task<IReadOnlyList<AIMessage>> GetRecentMessagesAsync(Guid conversationId, int maxCount, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AIMessage>>(Messages.Where(m => m.AIConversationId == conversationId).TakeLast(maxCount).ToList());

        public Task<int> GetMessageCountAsync(Guid conversationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Messages.Count(m => m.AIConversationId == conversationId));

        public Task AddConversationAsync(AIConversation conversation, CancellationToken cancellationToken = default)
        {
            Conversations.Add(conversation);
            return Task.CompletedTask;
        }

        public Task AddMessageAsync(AIMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class InMemoryUsageLogRepository(int seededCount) : IAiUsageLogRepository
    {
        public Task<T> WithAdmissionLockAsync<T>(Guid tenantId, Func<Task<T>> admit, CancellationToken cancellationToken) => admit();
        public List<AIUsageLog> Logs { get; } = [];
        public Task<int> CountRequestsSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(seededCount + Logs.Count(l => l.CreatedAtUtc >= sinceUtc));

        public Task<AiUsageSummaryDto> GetSummaryAsync(DateTime utcTodayStart, int dailyLimit, CancellationToken cancellationToken = default) =>
            Task.FromResult(new AiUsageSummaryDto(Logs.Count, Logs.Count(l => l.Success), Logs.Count(l => !l.Success), 0, 0, 0, seededCount + Logs.Count, dailyLimit));

        public Task AddAsync(AIUsageLog log, CancellationToken cancellationToken = default)
        {
            Logs.Add(log);
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }
}
