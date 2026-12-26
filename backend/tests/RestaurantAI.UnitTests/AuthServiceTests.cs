using RestaurantAI.Application.DTOs.Auth;
using RestaurantAI.Application.Features.Authentication;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Identity;

namespace RestaurantAI.UnitTests;

public sealed class AuthServiceTests
{
    [Fact]
    public async Task RegisterRestaurantOwnerAsync_ProvisionsTenantRestaurantBranchAndTokens()
    {
        var repo = new InMemoryIdentityRepository();
        var tenantContext = new TenantContext();
        var service = new AuthService(repo, new PasswordHasher(), new FakeJwtGenerator(), tenantContext);

        var response = await service.RegisterRestaurantOwnerAsync(new RegisterRestaurantRequest(
            RestaurantName: "Olive & Vine",
            OwnerFirstName: "Elena",
            OwnerLastName: "Stone",
            Email: "elena@olivevine.com",
            Password: "Password123!",
            PhoneNumber: "+15550100",
            CuisineType: "Mediterranean",
            BranchName: "Downtown",
            BranchAddress: "123 Main St",
            BranchCity: "Austin"));

        Assert.NotNull(response.User.TenantId);
        Assert.Equal(UserRole.RestaurantOwner, response.User.Role);
        Assert.Single(repo.Tenants);
        Assert.Single(repo.Restaurants);
        Assert.Single(repo.Branches);
        Assert.Equal(response.User.TenantId, tenantContext.TenantId);
    }

    [Fact]
    public async Task LoginAsync_InvalidPassword_ThrowsDomainException()
    {
        var repo = new InMemoryIdentityRepository();
        var hasher = new PasswordHasher();
        var tenantId = Guid.NewGuid();
        repo.Users.Add(new User(tenantId, "owner@test.com", hasher.Hash("Correct123!"), "Test", "Owner", UserRole.RestaurantOwner));

        var service = new AuthService(repo, hasher, new FakeJwtGenerator(), new TenantContext());

        await Assert.ThrowsAsync<DomainException>(() =>
            service.LoginAsync(new LoginRequest("owner@test.com", "Wrong123!")));
    }

    private sealed class FakeJwtGenerator : IJwtTokenGenerator
    {
        public (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(User user) =>
            ($"token-{user.Id}", DateTime.UtcNow.AddHours(1));

        public string GenerateRefreshToken() => Guid.NewGuid().ToString("N");
        public string HashToken(string rawToken) => $"hash-{rawToken}";
    }

    private sealed class InMemoryIdentityRepository : IIdentityRepository
    {
        public List<Tenant> Tenants { get; } = [];
        public List<Restaurant> Restaurants { get; } = [];
        public List<RestaurantBranch> Branches { get; } = [];
        public List<User> Users { get; } = [];
        public List<RefreshToken> RefreshTokens { get; } = [];

        public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) =>
            Task.FromResult(Users.Any(u => u.Email == email));

        public Task<bool> TenantSlugExistsAsync(string slug, CancellationToken ct = default) =>
            Task.FromResult(Tenants.Any(t => t.Slug == slug));

        public Task<User?> GetUserByEmailAsync(string email, CancellationToken ct = default) =>
            Task.FromResult(Users.FirstOrDefault(u => u.Email == email));

        public Task<User?> GetUserByIdAsync(Guid userId, CancellationToken ct = default) =>
            Task.FromResult(Users.FirstOrDefault(u => u.Id == userId));

        public Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken ct = default) =>
            Task.FromResult(RefreshTokens.FirstOrDefault(r => r.TokenHash == tokenHash));

        public Task<SubscriptionPlan?> GetPlanByCodeAsync(string code, CancellationToken ct = default) =>
            Task.FromResult<SubscriptionPlan?>(null);

        public Task<Restaurant?> GetCurrentRestaurantAsync(CancellationToken ct = default) =>
            Task.FromResult(Restaurants.FirstOrDefault());

        public Task<IReadOnlyList<Tenant>> GetAllTenantsAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Tenant>>(Tenants);

        public Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(Tenants.FirstOrDefault(t => t.Id == tenantId));

        public Task AddTenantAsync(Tenant tenant, CancellationToken ct = default)
        {
            Tenants.Add(tenant);
            return Task.CompletedTask;
        }

        public Task AddRestaurantAsync(Restaurant restaurant, CancellationToken ct = default)
        {
            Restaurants.Add(restaurant);
            return Task.CompletedTask;
        }

        public Task AddBranchAsync(RestaurantBranch branch, CancellationToken ct = default)
        {
            Branches.Add(branch);
            return Task.CompletedTask;
        }

        public Task AddSubscriptionAsync(Subscription subscription, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task AddUserAsync(User user, CancellationToken ct = default)
        {
            Users.Add(user);
            return Task.CompletedTask;
        }

        public Task AddRefreshTokenAsync(RefreshToken refreshToken, CancellationToken ct = default)
        {
            RefreshTokens.Add(refreshToken);
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default) => Task.FromResult(1);
    }
}
