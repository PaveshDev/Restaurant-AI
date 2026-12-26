namespace RestaurantAI.Domain.Common;

/// <summary>
/// Contract implemented by every restaurant-owned entity requiring strict tenant isolation.
/// </summary>
public interface ITenantEntity
{
    Guid TenantId { get; }
}
