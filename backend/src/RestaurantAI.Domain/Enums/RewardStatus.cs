namespace RestaurantAI.Domain.Enums;

/// <summary>
/// Lifecycle state of an issued customer reward.
/// </summary>
public enum RewardStatus
{
    Active = 1,
    Redeemed = 2,
    Expired = 3,
    Cancelled = 4
}
