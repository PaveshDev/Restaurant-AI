using System.Text.Json.Serialization;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Application.Features.AiAssistant;

public sealed record MenuKnowledgeIngredientDto(string Name, bool IsOptional);

public sealed record MenuKnowledgeAllergenDto(
    [property: JsonConverter(typeof(JsonStringEnumConverter))] Allergen Allergen,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] AllergenSeverity Severity,
    string? Notes);

public sealed record MenuKnowledgeItemDto(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string? ImageUrl,
    bool IsAvailable,
    bool AllergenInfoVerified,
    IReadOnlyList<MenuKnowledgeIngredientDto> Ingredients,
    IReadOnlyList<MenuKnowledgeAllergenDto> Allergens);

public sealed record MenuKnowledgeNoteDto(Guid Id, string Title, string Content);

public sealed record MenuKnowledgeSnapshotDto(
    Guid TenantId,
    Guid RestaurantId,
    string RestaurantName,
    string Currency,
    bool AiAssistantEnabled,
    string? AiGreeting,
    int DailyAiMessageLimit,
    IReadOnlyList<MenuKnowledgeItemDto> Items,
    IReadOnlyList<MenuKnowledgeNoteDto> KnowledgeNotes,
    DateTime GeneratedAtUtc);

public sealed record AiChatTurnDto(string Role, string Content);

public sealed record AiAssistantChatRequest(
    Guid TenantId,
    string RestaurantName,
    string Currency,
    string UserMessage,
    IReadOnlyList<AiChatTurnDto> History,
    IReadOnlyList<MenuKnowledgeItemDto> MenuItems,
    IReadOnlyList<MenuKnowledgeNoteDto> KnowledgeNotes);

public sealed record AiAssistantChatResponse(
    string Reply,
    IReadOnlyList<Guid> ReferencedItemIds,
    bool NeedsServerConfirmation,
    string ModelName,
    int InputTokens,
    int OutputTokens,
    int LatencyMs,
    bool Success,
    string? ErrorCategory = null);

public sealed record PublicChatRequest(Guid? ConversationId, string Message);

public sealed record PublicChatDishDto(
    Guid Id,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string? ImageUrl,
    bool AllergenInfoVerified,
    IReadOnlyList<MenuKnowledgeIngredientDto> Ingredients,
    IReadOnlyList<MenuKnowledgeAllergenDto> Allergens);

public sealed record PublicChatResponse(
    Guid ConversationId,
    string Reply,
    IReadOnlyList<PublicChatDishDto> Dishes,
    string Disclaimer,
    bool NeedsServerConfirmation,
    bool FallbackToMenu);

public sealed record PublicChatHistoryMessageDto(
    Guid Id,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] AIMessageRole Role,
    string Content,
    IReadOnlyList<PublicChatDishDto> Dishes,
    bool NeedsServerConfirmation,
    DateTime CreatedAtUtc);

public sealed record PublicChatHistoryResponse(
    Guid ConversationId,
    bool AiAssistantEnabled,
    string? Greeting,
    string Disclaimer,
    IReadOnlyList<PublicChatHistoryMessageDto> Messages);

public sealed record AiSettingsDto(
    bool AiAssistantEnabled,
    string? AiGreeting,
    int DailyAiMessageLimit);

public sealed record UpdateAiSettingsRequest(
    bool AiAssistantEnabled,
    string? AiGreeting,
    int? DailyAiMessageLimit = null);

public sealed record RestaurantKnowledgeDto(
    Guid Id,
    string Title,
    string Content,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record UpsertRestaurantKnowledgeRequest(
    string Title,
    string Content,
    bool IsActive = true);

public sealed record AiUsageSummaryDto(
    int TotalRequests,
    int SuccessfulRequests,
    int FailedRequests,
    long TotalInputTokens,
    long TotalOutputTokens,
    double AverageLatencyMs,
    int RequestsTodayUtc,
    int DailyLimit);
