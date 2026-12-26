using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// An issued reward instance belonging to a customer within a tenant.
/// </summary>
public sealed class CustomerReward : TenantBaseEntity
{
    private CustomerReward() { }

    public CustomerReward(
        Guid tenantId,
        Guid customerId,
        RewardType rewardType,
        string title,
        string code,
        DateTime issuedAtUtc,
        DateTime expiresAtUtc)
    {
        SetTenant(tenantId);

        if (customerId == Guid.Empty)
            throw new DomainException("CustomerId is required.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Reward title is required.");
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Reward code is required.");
        if (expiresAtUtc <= issuedAtUtc)
            throw new DomainException("Reward expiry must be after issue time.");

        CustomerId = customerId;
        RewardType = rewardType;
        Title = title.Trim();
        Code = code.Trim().ToUpperInvariant();
        IssuedAtUtc = issuedAtUtc;
        ExpiresAtUtc = expiresAtUtc;
        Status = RewardStatus.Active;
    }

    public void Redeem(DateTime now)
    {
        if (Status != RewardStatus.Active || now >= ExpiresAtUtc)
            throw new DomainException("This reward is no longer available.");
        Status = RewardStatus.Redeemed;
        RedeemedAtUtc = now;
    }

    public void Cancel() => Status = RewardStatus.Cancelled;
    public int? BirthdayYear { get; private set; }
    public void SetBirthdayYear(int year) => BirthdayYear = year;
    public void Expire(DateTime now)
    {
        if (Status == RewardStatus.Active && ExpiresAtUtc <= now) Status = RewardStatus.Expired;
    }

    public Guid CustomerId { get; private set; }
    public RewardType RewardType { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public DateTime IssuedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public RewardStatus Status { get; private set; }
    public DateTime? RedeemedAtUtc { get; private set; }

    public Customer? Customer { get; private set; }
}
