using RestaurantAI.Application.DTOs.Restaurants;
using RestaurantAI.Application.DTOs.Tenants;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Restaurants;

/// <summary>
/// Tenant-scoped restaurant settings, branch management, and automation default operations.
/// </summary>
public sealed class RestaurantService : IRestaurantService
{
    private readonly IIdentityRepository _repository;
    private readonly ITenantContext _tenantContext;
    private readonly IPhoneNumberNormalizer _phoneNormalizer;

    public RestaurantService(IIdentityRepository repository, ITenantContext tenantContext, IPhoneNumberNormalizer phoneNormalizer)
    {
        _repository = repository;
        _tenantContext = tenantContext;
        _phoneNormalizer = phoneNormalizer;
    }

    public async Task<RestaurantSummaryDto> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var restaurant = await RequireCurrentRestaurantAsync(cancellationToken);
        return MapSummary(restaurant);
    }

    public async Task<RestaurantSummaryDto> UpdateProfileAsync(
        UpdateRestaurantProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var restaurant = await RequireCurrentRestaurantAsync(cancellationToken);
        restaurant.UpdateProfile(
            request.Name,
            request.Description,
            request.CuisineType,
            request.LogoUrl,
            request.GoogleReviewUrl,
            request.DefaultCountryCode is null ? null : _phoneNormalizer.NormalizeCountryCode(request.DefaultCountryCode));

        await _repository.SaveChangesAsync(cancellationToken);
        return MapSummary(restaurant);
    }

    public async Task<RestaurantSummaryDto> UpdateAutomationDefaultsAsync(
        UpdateAutomationDefaultsRequest request,
        CancellationToken cancellationToken = default)
    {
        var restaurant = await RequireCurrentRestaurantAsync(cancellationToken);
        restaurant.UpdateAutomationDefaults(
            request.WelcomeDealTitle,
            request.WelcomeDealValidDays,
            request.BirthdayLeadDays,
            request.RewardReminderDaysBeforeExpiry);

        await _repository.SaveChangesAsync(cancellationToken);
        return MapSummary(restaurant);
    }

    public async Task<BranchDto> AddBranchAsync(
        CreateBranchRequest request,
        CancellationToken cancellationToken = default)
    {
        var restaurant = await RequireCurrentRestaurantAsync(cancellationToken);
        var branch = new RestaurantBranch(
            restaurant.TenantId,
            restaurant.Id,
            request.Name,
            request.Address,
            request.City,
            string.IsNullOrWhiteSpace(request.Phone) ? null :
                _phoneNormalizer.NormalizeToE164(request.Phone, restaurant.DefaultCountryCode),
            request.TimeZone);

        await _repository.AddBranchAsync(branch, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return new BranchDto(
            branch.Id,
            branch.Name,
            branch.Address,
            branch.City,
            branch.Phone,
            branch.TimeZone,
            branch.IsActive);
    }

    private async Task<Restaurant> RequireCurrentRestaurantAsync(CancellationToken cancellationToken)
    {
        if (!_tenantContext.TenantId.HasValue)
        {
            throw new TenantAccessException("Active tenant context is required.");
        }

        return await _repository.GetCurrentRestaurantAsync(cancellationToken)
               ?? throw new DomainException("Restaurant profile not found for the current tenant.");
    }

    private static RestaurantSummaryDto MapSummary(Restaurant restaurant)
    {
        var branches = restaurant.Branches
            .Select(b => new BranchDto(b.Id, b.Name, b.Address, b.City, b.Phone, b.TimeZone, b.IsActive))
            .ToList();

        return new RestaurantSummaryDto(
            restaurant.Id,
            restaurant.TenantId,
            restaurant.Name,
            restaurant.Slug,
            restaurant.Description,
            restaurant.CuisineType,
            restaurant.LogoUrl,
            restaurant.GoogleReviewUrl,
            restaurant.WelcomeDealTitle,
            restaurant.WelcomeDealValidDays,
            restaurant.BirthdayLeadDays,
            restaurant.RewardReminderDaysBeforeExpiry,
            branches,
            restaurant.DefaultCountryCode);
    }
}

/// <summary>
/// Central SaaS administration service restricted to SuperAdmin users.
/// </summary>
public sealed class TenantAdminService : ITenantAdminService
{
    private readonly IIdentityRepository _repository;
    private readonly ITenantContext _tenantContext;

    public TenantAdminService(IIdentityRepository repository, ITenantContext tenantContext)
    {
        _repository = repository;
        _tenantContext = tenantContext;
    }

    public async Task<IReadOnlyList<TenantSummaryDto>> ListTenantsAsync(CancellationToken cancellationToken = default)
    {
        EnsureSuperAdmin();
        var tenants = await _repository.GetAllTenantsAsync(cancellationToken);
        return tenants.Select(MapTenant).ToList();
    }

    public async Task<TenantSummaryDto> UpdateStatusAsync(
        Guid tenantId,
        UpdateTenantStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureSuperAdmin();
        var tenant = await _repository.GetTenantByIdAsync(tenantId, cancellationToken)
                     ?? throw new DomainException("Tenant not found.");

        tenant.UpdateStatus(request.Status);
        await _repository.SaveChangesAsync(cancellationToken);
        return MapTenant(tenant);
    }

    private void EnsureSuperAdmin()
    {
        if (!_tenantContext.IsSuperAdmin)
        {
            throw new TenantAccessException("SuperAdmin privileges are required.");
        }
    }

    private static TenantSummaryDto MapTenant(Tenant tenant) =>
        new(
            tenant.Id,
            tenant.Name,
            tenant.Slug,
            tenant.ContactEmail,
            tenant.ContactPhone,
            tenant.Status,
            tenant.CreatedAtUtc);
}
