using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Repositories;

public sealed class RestaurantKnowledgeRepository : IRestaurantKnowledgeRepository
{
    private readonly ApplicationDbContext _dbContext;

    public RestaurantKnowledgeRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<RestaurantKnowledge>> ListAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.RestaurantKnowledges
            .OrderByDescending(k => k.IsActive)
            .ThenBy(k => k.Title)
            .ToListAsync(cancellationToken);

    public Task<RestaurantKnowledge?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.RestaurantKnowledges.FirstOrDefaultAsync(k => k.Id == id, cancellationToken);

    public async Task AddAsync(RestaurantKnowledge note, CancellationToken cancellationToken = default) =>
        await _dbContext.RestaurantKnowledges.AddAsync(note, cancellationToken);

    public void Remove(RestaurantKnowledge note) =>
        _dbContext.RestaurantKnowledges.Remove(note);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
