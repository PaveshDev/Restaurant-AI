using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Repositories;

public sealed class AiConversationRepository : IAiConversationRepository
{
    private readonly ApplicationDbContext _dbContext;

    public AiConversationRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<AIConversation?> GetByIdForTableAsync(
        Guid conversationId,
        Guid restaurantTableId,
        CancellationToken cancellationToken = default) =>
        _dbContext.AIConversations
            .FirstOrDefaultAsync(c => c.Id == conversationId && c.RestaurantTableId == restaurantTableId, cancellationToken);

    public async Task<IReadOnlyList<AIMessage>> GetRecentMessagesAsync(
        Guid conversationId,
        int maxCount,
        CancellationToken cancellationToken = default)
    {
        var messages = await _dbContext.AIMessages
            .AsNoTracking()
            .Where(m => m.AIConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAtUtc)
            .Take(maxCount)
            .ToListAsync(cancellationToken);

        messages.Reverse();
        return messages;
    }

    public Task<int> GetMessageCountAsync(Guid conversationId, CancellationToken cancellationToken = default) =>
        _dbContext.AIMessages.CountAsync(m => m.AIConversationId == conversationId, cancellationToken);

    public async Task AddConversationAsync(AIConversation conversation, CancellationToken cancellationToken = default) =>
        await _dbContext.AIConversations.AddAsync(conversation, cancellationToken);

    public async Task AddMessageAsync(AIMessage message, CancellationToken cancellationToken = default) =>
        await _dbContext.AIMessages.AddAsync(message, cancellationToken);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
