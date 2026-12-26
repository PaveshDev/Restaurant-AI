using RestaurantAI.Application.Features.AiAssistant;

namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Builds and short-term caches compact, tenant-scoped menu + knowledge snapshots for the AI assistant.
/// </summary>
public interface IMenuKnowledgeProvider
{
    Task<MenuKnowledgeSnapshotDto> GetSnapshotAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid branchId,
        CancellationToken cancellationToken = default);

    void InvalidateTenant(Guid tenantId);
}
