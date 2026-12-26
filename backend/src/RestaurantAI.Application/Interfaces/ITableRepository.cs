using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Tenant-scoped persistence operations for restaurant dining tables and QR tokens.
/// </summary>
public interface ITableRepository
{
    Task<IReadOnlyList<RestaurantTable>> ListAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<RestaurantTable?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<RestaurantBranch?> GetBranchByIdAsync(Guid branchId, CancellationToken cancellationToken = default);
    Task<bool> QrTokenExistsAsync(string qrToken, CancellationToken cancellationToken = default);
    Task AddAsync(RestaurantTable table, CancellationToken cancellationToken = default);
    void Remove(RestaurantTable table);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
