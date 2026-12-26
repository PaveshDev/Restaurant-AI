namespace RestaurantAI.Domain.Enums;

/// <summary>
/// Commercial lifecycle state for a SaaS tenant account.
/// </summary>
public enum TenantStatus
{
    Trial = 1,
    Active = 2,
    Suspended = 3,
    Cancelled = 4
}
