using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Telemetry log for every AI inference attempt, tracking token usage, latency, and outcome per tenant.
/// </summary>
public sealed class AIUsageLog : TenantBaseEntity
{
    private AIUsageLog() { }

    public AIUsageLog(
        Guid tenantId,
        Guid? aiConversationId,
        string modelName,
        int inputTokens,
        int outputTokens,
        int latencyMs,
        bool success,
        string? errorCategory = null)
    {
        SetTenant(tenantId);

        if (string.IsNullOrWhiteSpace(modelName))
            throw new DomainException("Model name is required.");

        AIConversationId = aiConversationId;
        RecordOutcome(modelName, inputTokens, outputTokens, latencyMs, success, errorCategory);
    }

    public void RecordOutcome(string modelName, int inputTokens, int outputTokens, int latencyMs, bool success, string? errorCategory)
    {
        ModelName = modelName.Trim();
        InputTokens = Math.Max(0, inputTokens);
        OutputTokens = Math.Max(0, outputTokens);
        LatencyMs = Math.Max(0, latencyMs);
        Success = success;
        ErrorCategory = string.IsNullOrWhiteSpace(errorCategory) ? null : errorCategory.Trim();
    }

    public Guid? AIConversationId { get; private set; }
    public string ModelName { get; private set; } = string.Empty;
    public int InputTokens { get; private set; }
    public int OutputTokens { get; private set; }
    public int LatencyMs { get; private set; }
    public bool Success { get; private set; }
    public string? ErrorCategory { get; private set; }
}
