namespace RestaurantAI.Application.Features.Rewards;

public interface IWelcomeRewardService
{
    Task<WelcomeRewardResult> IssueOrGetWelcomeOfferAsync(
        Guid tenantId,
        Guid customerId,
        string restaurantSlug,
        string dealTitle,
        int validDays,
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}
