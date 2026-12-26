using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Repositories;

/// <summary>
/// EF Core repository implementing SaaS onboarding, identity lookup, and tenant queries.
/// </summary>
public sealed class IdentityRepository : IIdentityRepository
{
    private readonly ApplicationDbContext _dbContext;

    public IdentityRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default) =>
        _dbContext.Users.AnyAsync(u => u.Email == email, cancellationToken);

    public Task<bool> TenantSlugExistsAsync(string slug, CancellationToken cancellationToken = default) =>
        _dbContext.Tenants.AnyAsync(t => t.Slug == slug, cancellationToken);

    public Task<User?> GetUserByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        _dbContext.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

    public Task<User?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        _dbContext.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

    public Task<SubscriptionPlan?> GetPlanByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        _dbContext.SubscriptionPlans.FirstOrDefaultAsync(p => p.Code == code, cancellationToken);

    public Task<Restaurant?> GetCurrentRestaurantAsync(CancellationToken cancellationToken = default) =>
        _dbContext.Restaurants
            .Include(r => r.Branches)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Tenant>> GetAllTenantsAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.Tenants
            .OrderByDescending(t => t.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        _dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);

    public async Task AddTenantAsync(Tenant tenant, CancellationToken cancellationToken = default) =>
        await _dbContext.Tenants.AddAsync(tenant, cancellationToken);

    public async Task AddRestaurantAsync(Restaurant restaurant, CancellationToken cancellationToken = default) =>
        await _dbContext.Restaurants.AddAsync(restaurant, cancellationToken);

    public async Task AddBranchAsync(RestaurantBranch branch, CancellationToken cancellationToken = default) =>
        await _dbContext.RestaurantBranches.AddAsync(branch, cancellationToken);

    public async Task AddSubscriptionAsync(Subscription subscription, CancellationToken cancellationToken = default) =>
        await _dbContext.Subscriptions.AddAsync(subscription, cancellationToken);

    public async Task AddUserAsync(User user, CancellationToken cancellationToken = default) =>
        await _dbContext.Users.AddAsync(user, cancellationToken);

    public async Task AddRefreshTokenAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default) =>
        await _dbContext.RefreshTokens.AddAsync(refreshToken, cancellationToken);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
