using RestaurantAI.Application.DTOs.Restaurants;
using RestaurantAI.Application.DTOs.Tenants;

namespace RestaurantAI.Application.Features.Restaurants;

public interface IRestaurantService
{
    Task<RestaurantSummaryDto> GetCurrentAsync(CancellationToken cancellationToken = default);
    Task<RestaurantSummaryDto> UpdateProfileAsync(UpdateRestaurantProfileRequest request, CancellationToken cancellationToken = default);
    Task<RestaurantSummaryDto> UpdateAutomationDefaultsAsync(UpdateAutomationDefaultsRequest request, CancellationToken cancellationToken = default);
    Task<BranchDto> AddBranchAsync(CreateBranchRequest request, CancellationToken cancellationToken = default);
}

public interface ITenantAdminService
{
    Task<IReadOnlyList<TenantSummaryDto>> ListTenantsAsync(CancellationToken cancellationToken = default);
    Task<TenantSummaryDto> UpdateStatusAsync(Guid tenantId, UpdateTenantStatusRequest request, CancellationToken cancellationToken = default);
}
