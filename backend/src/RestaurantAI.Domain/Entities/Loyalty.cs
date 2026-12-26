using System.Security.Cryptography;
using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

public sealed partial class Restaurant
{
    public decimal PointsRate { get; set; } = 1;
    public int RedemptionBonus { get; set; }
    public int ReferralLimit { get; set; } = 10;
    public int ReferralDays { get; set; } = 30;
    public string FriendOffer { get; set; } = "10% off your first visit";
    public string HostOffer { get; set; } = "10% off your next visit";
    public int AttributionDays { get; set; } = 7;
    public int? SmsQuota { get; set; }
    public int? EmailQuota { get; set; }
    public int? AiQuota { get; set; }
}

public sealed class LoyaltyAccount : TenantBaseEntity
{
    private LoyaltyAccount() { }
    public LoyaltyAccount(Customer customer)
    {
        SetTenant(customer.TenantId);
        CustomerId = customer.Id;
    }
    public Guid CustomerId { get; private set; }
    public int Balance { get; private set; }
    public string? Wallet { get; set; }
    public string? ReferralToken { get; set; }
    public static string Token() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public LoyaltyTransaction Post(int delta, string kind, Guid reference, Guid actor, string reason)
    {
        if (delta == 0 || (long)Balance + delta is < 0 or > int.MaxValue)
            throw new DomainException("Check the points amount and available balance.");
        Balance += delta;
        return new LoyaltyTransaction(this, delta, kind, reference, actor, reason);
    }
}

public sealed class LoyaltyTransaction : TenantBaseEntity
{
    private LoyaltyTransaction() { }
    internal LoyaltyTransaction(LoyaltyAccount account, int delta, string kind, Guid reference, Guid actor, string reason)
    {
        SetTenant(account.TenantId);
        CustomerId = account.CustomerId;
        Delta = delta;
        Kind = kind;
        Reference = reference;
        Actor = actor;
        Reason = reason;
    }
    public Guid CustomerId { get; private set; }
    public int Delta { get; private set; }
    public string Kind { get; private set; } = "";
    public Guid Reference { get; private set; }
    public Guid Actor { get; private set; }
    public string Reason { get; private set; } = "";
}

public sealed class LoyaltyReward : TenantBaseEntity
{
    private LoyaltyReward() { }
    public LoyaltyReward(Guid tenantId) => SetTenant(tenantId);
    public string Name { get; set; } = "";
    public int Cost { get; set; }
    public int Days { get; set; }
    public bool Active { get; set; }
}

public sealed class RewardRedemption : TenantBaseEntity
{
    private RewardRedemption() { }
    public RewardRedemption(CustomerReward reward, Guid staff, Guid? orderId, Guid? branchId, string? voidReason = null)
    {
        SetTenant(reward.TenantId);
        RewardId = reward.Id;
        CustomerId = reward.CustomerId;
        Actor = staff;
        OrderId = orderId;
        BranchId = branchId;
        Reason = voidReason;
        IsVoid = voidReason != null;
    }
    public Guid CustomerId { get; private set; }
    public Guid RewardId { get; private set; }
    public Guid Actor { get; private set; }
    public Guid? OrderId { get; private set; }
    public Guid? BranchId { get; private set; }
    public bool IsVoid { get; private set; }
    public string? Reason { get; private set; }
}

public sealed class Referral : TenantBaseEntity
{
    private Referral() { }
    public Referral(LoyaltyAccount host, Guid friend)
    {
        SetTenant(host.TenantId);
        ReferrerId = host.CustomerId;
        FriendId = friend;
    }
    public Guid ReferrerId { get; private set; }
    public Guid FriendId { get; private set; }
    public DateTime? QualifiedUtc { get; set; }
}

public sealed class ReferralReward : TenantBaseEntity
{
    private ReferralReward() { }
    public ReferralReward(Referral referral, CustomerReward reward)
    {
        SetTenant(referral.TenantId);
        ReferralId = referral.Id;
        CustomerId = reward.CustomerId;
        RewardId = reward.Id;
    }
    public Guid ReferralId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid RewardId { get; private set; }
}

public sealed class AccessLink : BaseEntity
{
    public Guid UserId { get; set; }
    public string Digest { get; set; } = "";
    public DateTime ExpiresUtc { get; set; }
    public bool Invitation { get; set; }
    public bool Used { get; set; }
}

public sealed class AdminAction : BaseEntity
{
    public Guid Actor { get; set; }
    public Guid Target { get; set; }
    public string Details { get; set; } = "";
}
