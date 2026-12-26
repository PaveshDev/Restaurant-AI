using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Application.Interfaces;

public interface IRestaurantKnowledgeRepository
{
    Task<IReadOnlyList<RestaurantKnowledge>> ListAsync(CancellationToken cancellationToken = default);
    Task<RestaurantKnowledge?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(RestaurantKnowledge note, CancellationToken cancellationToken = default);
    void Remove(RestaurantKnowledge note);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
