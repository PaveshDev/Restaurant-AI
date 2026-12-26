using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Commercial SaaS tier defining branch, AI usage, and SMS/Email quotas.
/// </summary>
public sealed class SubscriptionPlan : BaseEntity
{
    private SubscriptionPlan() { }

    public SubscriptionPlan(
        string code,
        string name,
        decimal monthlyPrice,
        int maxBranches,
        int monthlyAiMessageLimit,
        int monthlySmsLimit)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Plan code is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Plan name is required.");
        if (monthlyPrice < 0)
            throw new DomainException("Monthly price cannot be negative.");

        Code = code.Trim().ToLowerInvariant();
        Name = name.Trim();
        MonthlyPrice = monthlyPrice;
        MaxBranches = maxBranches;
        MonthlyAiMessageLimit = monthlyAiMessageLimit;
        MonthlySmsLimit = monthlySmsLimit;
        IsActive = true;
    }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public decimal MonthlyPrice { get; private set; }
    public int MaxBranches { get; private set; }
    public int MonthlyAiMessageLimit { get; private set; }
    public int MonthlyEmailLimit { get; private set; } = 5000;
    public int MonthlySmsLimit { get; private set; }
    public bool IsActive { get; private set; }
}
