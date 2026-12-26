namespace RestaurantAI.Domain.Enums;

/// <summary>
/// Billing lifecycle status for a tenant subscription.
/// </summary>
public enum SubscriptionStatus
{
    Trialing = 1,
    Active = 2,
    PastDue = 3,
    Cancelled = 4
}
