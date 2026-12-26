using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Application.Interfaces;

namespace RestaurantAI.Infrastructure.AI;

/// <summary>
/// v1 menu retriever returning the full tenant-scoped menu snapshot.
/// Future versions can swap in a pgvector semantic/hybrid retriever behind <see cref="IMenuRetriever"/>
/// without changing ChatService or API callers.
/// </summary>
public sealed class DefaultMenuRetriever : IMenuRetriever
{
    private readonly IMenuKnowledgeProvider _knowledgeProvider;

    public DefaultMenuRetriever(IMenuKnowledgeProvider knowledgeProvider)
    {
        _knowledgeProvider = knowledgeProvider;
    }

    public Task<MenuKnowledgeSnapshotDto> RetrieveAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid branchId,
        string userQuery,
        CancellationToken cancellationToken = default) =>
        _knowledgeProvider.GetSnapshotAsync(tenantId, restaurantId, branchId, cancellationToken);
}
