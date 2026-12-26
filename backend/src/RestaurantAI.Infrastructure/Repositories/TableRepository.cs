using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Repositories;

public sealed class TableRepository : ITableRepository
{
    private readonly ApplicationDbContext _dbContext;

    public TableRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<RestaurantTable>> ListAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.RestaurantTables
            .Include(t => t.Branch)
            .AsQueryable();

        if (branchId.HasValue)
        {
            query = query.Where(t => t.RestaurantBranchId == branchId.Value);
        }

        return await query
            .OrderBy(t => t.Label)
            .ToListAsync(cancellationToken);
    }

    public Task<RestaurantTable?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.RestaurantTables
            .Include(t => t.Branch)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<RestaurantBranch?> GetBranchByIdAsync(Guid branchId, CancellationToken cancellationToken = default) =>
        _dbContext.RestaurantBranches
            .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);

    public Task<bool> QrTokenExistsAsync(string qrToken, CancellationToken cancellationToken = default) =>
        _dbContext.RestaurantTables
            .IgnoreQueryFilters()
            .AnyAsync(t => t.QrToken == qrToken, cancellationToken);

    public async Task AddAsync(RestaurantTable table, CancellationToken cancellationToken = default) =>
        await _dbContext.RestaurantTables.AddAsync(table, cancellationToken);

    public void Remove(RestaurantTable table) =>
        _dbContext.RestaurantTables.Remove(table);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
