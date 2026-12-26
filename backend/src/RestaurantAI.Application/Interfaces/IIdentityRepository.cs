using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Persistence operations for SaaS onboarding, identity, and tenant administration.
/// </summary>
public interface IIdentityRepository
{
    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> TenantSlugExistsAsync(string slug, CancellationToken cancellationToken = default);
    Task<User?> GetUserByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<User?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task<SubscriptionPlan?> GetPlanByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<Restaurant?> GetCurrentRestaurantAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Tenant>> GetAllTenantsAsync(CancellationToken cancellationToken = default);
    Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task AddTenantAsync(Tenant tenant, CancellationToken cancellationToken = default);
    Task AddRestaurantAsync(Restaurant restaurant, CancellationToken cancellationToken = default);
    Task AddBranchAsync(RestaurantBranch branch, CancellationToken cancellationToken = default);
    Task AddSubscriptionAsync(Subscription subscription, CancellationToken cancellationToken = default);
    Task AddUserAsync(User user, CancellationToken cancellationToken = default);
    Task AddRefreshTokenAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
