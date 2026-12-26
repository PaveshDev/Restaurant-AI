using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Tenant-scoped persistence operations for issued customer rewards.
/// </summary>
public interface IRewardRepository
{
    Task<CustomerReward?> GetLatestByCustomerAndTypeAsync(
        Guid customerId,
        RewardType rewardType,
        CancellationToken cancellationToken = default);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default);
    Task AddAsync(CustomerReward reward, CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists the reward and returns false if a unique code collision occurred so the caller can retry.
    /// </summary>
    Task<bool> TrySaveUniqueRewardAsync(CustomerReward reward, CancellationToken cancellationToken = default);
}
