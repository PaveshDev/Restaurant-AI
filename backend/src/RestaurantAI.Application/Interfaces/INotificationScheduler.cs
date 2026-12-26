namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Queues signup and review messages for the tenant.
/// </summary>
public interface INotificationScheduler
{
    Task ScheduleReviewAsync(Guid tenantId, Guid orderId, CancellationToken cancellationToken = default);

    Task ScheduleWelcomeOfferAsync(
        Guid tenantId,
        Guid customerId,
        Guid rewardId,
        CancellationToken cancellationToken = default);
}
