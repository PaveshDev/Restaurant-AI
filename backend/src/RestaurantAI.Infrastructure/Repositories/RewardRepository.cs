using Microsoft.EntityFrameworkCore;
using Npgsql;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Repositories;

public sealed class RewardRepository : IRewardRepository
{
    private readonly ApplicationDbContext _dbContext;

    public RewardRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<CustomerReward?> GetLatestByCustomerAndTypeAsync(
        Guid customerId,
        RewardType rewardType,
        CancellationToken cancellationToken = default) =>
        _dbContext.CustomerRewards
            .Where(r => r.CustomerId == customerId && r.RewardType == rewardType)
            .OrderByDescending(r => r.IssuedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default) =>
        _dbContext.CustomerRewards.AnyAsync(r => r.Code == code, cancellationToken);

    public async Task AddAsync(CustomerReward reward, CancellationToken cancellationToken = default) =>
        await _dbContext.CustomerRewards.AddAsync(reward, cancellationToken);

    public async Task<bool> TrySaveUniqueRewardAsync(CustomerReward reward, CancellationToken cancellationToken = default)
    {
        await _dbContext.CustomerRewards.AddAsync(reward, cancellationToken);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            _dbContext.Entry(reward).State = EntityState.Detached;
            return false;
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        if (ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation)
            return true;

        var msg = ex.InnerException?.Message ?? ex.Message;
        return msg.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase)
               || msg.Contains("duplicate key", StringComparison.OrdinalIgnoreCase);
    }
}
