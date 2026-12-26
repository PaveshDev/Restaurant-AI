using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Active or historical subscription binding a tenant to a SaaS plan.
/// </summary>
public sealed class Subscription : TenantBaseEntity
{
    private Subscription() { }

    public Subscription(
        Guid tenantId,
        Guid subscriptionPlanId,
        SubscriptionStatus status,
        DateTime currentPeriodStartUtc,
        DateTime currentPeriodEndUtc)
    {
        SetTenant(tenantId);

        if (subscriptionPlanId == Guid.Empty)
            throw new DomainException("SubscriptionPlanId is required.");
        if (currentPeriodEndUtc <= currentPeriodStartUtc)
            throw new DomainException("Period end must be after period start.");

        SubscriptionPlanId = subscriptionPlanId;
        Status = status;
        CurrentPeriodStartUtc = currentPeriodStartUtc;
        CurrentPeriodEndUtc = currentPeriodEndUtc;
    }

    public Guid SubscriptionPlanId { get; private set; }
    public SubscriptionStatus Status { get; private set; }
    public DateTime CurrentPeriodStartUtc { get; private set; }
    public DateTime CurrentPeriodEndUtc { get; private set; }
    public string? ExternalBillingId { get; private set; }

    public Tenant? Tenant { get; private set; }
    public SubscriptionPlan? SubscriptionPlan { get; private set; }
}
