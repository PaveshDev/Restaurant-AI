using RestaurantAI.Application.Features.AiAssistant;

namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Retrieval boundary over restaurant menu knowledge.
/// v1 returns the full tenant menu snapshot; a future pgvector semantic retriever can implement this
/// interface without changing ChatService or callers.
/// </summary>
public interface IMenuRetriever
{
    Task<MenuKnowledgeSnapshotDto> RetrieveAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid branchId,
        string userQuery,
        CancellationToken cancellationToken = default);
}
