using System.Security.Cryptography;
using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Domain.Entities;

public enum NotificationKind { Welcome, Birthday, Expiry, ReviewInvitation, PhoneVerificationCode, ReferralInvitation, PointsEarned }
public enum NotificationState { Sending, Accepted, Rejected, Unknown, RateLimited, Suppressed, Queued, Sent, Delivered, Failed, Bounced, Skipped, DryRun, Unsubscribed }

public sealed class NotificationLog : TenantBaseEntity
{
    private NotificationLog() { }

    public NotificationLog(Guid tenantId, Guid? customerId, ConsentType channel, NotificationKind kind, string occurrence)
    {
        SetTenant(tenantId);
        CustomerId = customerId;
        Channel = channel;
        Kind = kind;
        Occurrence = occurrence;
    }

    public string? Reason { get; private set; }
    public string? MaskedRecipient { get; private set; }
    public int Segments { get; private set; }
    public string? EncodingName { get; private set; }
    public bool Suppressed { get; private set; }
    public DateTime? SentAtUtc { get; private set; }
    public Guid? NotificationId { get; private set; }
    public void Queue(Guid id)
    {
        NotificationId = id;
        State = NotificationState.Queued;
        Attempts = 0;
    }
    public void Begin(string mask, int segments, string encoding, DateTime now)
    {
        MaskedRecipient = mask;
        Segments = segments;
        EncodingName = encoding;
        Attempts++;
        SentAtUtc = now;
        Reason = null;
        State = NotificationState.Sending;
    }
    public void Outcome(NotificationState state, string? reason, bool suppress = false)
    {
        State = state;
        Reason = reason;
        Suppressed |= suppress;
        MarkUpdated();
    }
    public Guid? CustomerId { get; private set; }
    public ConsentType Channel { get; private set; }
    public NotificationKind Kind { get; private set; }
    public string Occurrence { get; private set; } = "";
    public string UnsubscribeToken { get; private set; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    public NotificationState State { get; private set; }
    public string? ProviderMessageId { get; private set; }
    public int? HttpStatus { get; private set; }
    public int Attempts { get; private set; } = 1;

    public void Record(NotificationState state, int? httpStatus, string? providerMessageId)
    {
        State = state;
        HttpStatus = httpStatus;
        ProviderMessageId = providerMessageId;
        MarkUpdated();
    }
}
