namespace RestaurantAI.Domain.Enums;

/// <summary>
/// Communication channel for explicit customer consent tracking.
/// </summary>
public enum ConsentType
{
    MarketingSms = 1,
    MarketingEmail = 2,
    TransactionalMessages = 3
}
