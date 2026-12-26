using RestaurantAI.Application.Interfaces;

namespace RestaurantAI.Infrastructure.Identity;

/// <summary>
/// Scoped implementation of <see cref="ITenantContext"/> populated per HTTP request or background job.
/// </summary>
public sealed class TenantContext : ITenantContext
{
    public Guid? TenantId { get; private set; }
    public Guid? RestaurantId { get; private set; }
    public bool IsSuperAdmin { get; private set; }
    public bool IsResolved => TenantId.HasValue || IsSuperAdmin;

    public void SetTenant(Guid tenantId, Guid? restaurantId = null, bool isSuperAdmin = false)
    {
        TenantId = tenantId == Guid.Empty ? null : tenantId;
        RestaurantId = restaurantId;
        IsSuperAdmin = isSuperAdmin;
    }
}
