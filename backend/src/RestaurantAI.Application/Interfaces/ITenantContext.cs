namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Provides the resolved tenant boundary for the current request or background job execution scope.
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }
    Guid? RestaurantId { get; }
    bool IsSuperAdmin { get; }
    bool IsResolved { get; }

    void SetTenant(Guid tenantId, Guid? restaurantId = null, bool isSuperAdmin = false);
}
