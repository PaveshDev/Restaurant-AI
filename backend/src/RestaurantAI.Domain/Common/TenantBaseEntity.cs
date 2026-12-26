namespace RestaurantAI.Domain.Common;

/// <summary>
/// Base class for all multi-tenant entities owned by a restaurant tenant.
/// </summary>
public abstract class TenantBaseEntity : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; protected set; }

    protected void SetTenant(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("TenantId cannot be empty.", nameof(tenantId));
        }

        TenantId = tenantId;
    }
}
