using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Application.Interfaces;

public interface IAiConversationRepository
{
    Task<AIConversation?> GetByIdForTableAsync(
        Guid conversationId,
        Guid restaurantTableId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AIMessage>> GetRecentMessagesAsync(
        Guid conversationId,
        int maxCount,
        CancellationToken cancellationToken = default);

    Task<int> GetMessageCountAsync(Guid conversationId, CancellationToken cancellationToken = default);
    Task AddConversationAsync(AIConversation conversation, CancellationToken cancellationToken = default);
    Task AddMessageAsync(AIMessage message, CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
