using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAI.Application.DTOs.Tenants;
using RestaurantAI.Application.Features.Restaurants;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = nameof(UserRole.SuperAdmin))]
public sealed class TenantsController : ControllerBase
{
    private readonly ITenantAdminService _tenantAdminService;

    public TenantsController(ITenantAdminService tenantAdminService)
    {
        _tenantAdminService = tenantAdminService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TenantSummaryDto>>> List(CancellationToken cancellationToken)
    {
        var tenants = await _tenantAdminService.ListTenantsAsync(cancellationToken);
        return Ok(tenants);
    }

    [HttpPatch("{tenantId:guid}/status")]
    public async Task<ActionResult<TenantSummaryDto>> UpdateStatus(
        Guid tenantId,
        [FromBody] UpdateTenantStatusRequest request,
        CancellationToken cancellationToken)
    {
        HttpContext.RequestServices.GetRequiredService<Infrastructure.Services.PlatformService>()
            .Audit(tenantId, "Status " + request.Status);
        var updated = await _tenantAdminService.UpdateStatusAsync(tenantId, request, cancellationToken);
        return Ok(updated);
    }
}
