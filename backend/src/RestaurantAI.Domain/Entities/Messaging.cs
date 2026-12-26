using System.Security.Cryptography;
using System.Text;
using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

public sealed class NotificationTemplate : TenantBaseEntity
{
    private NotificationTemplate() { }
    public Guid RestaurantId { get; private set; }
    public NotificationKind Kind { get; private set; }
    public ConsentType Channel { get; private set; }
    public string Subject { get; private set; } = "";
    public string Body { get; private set; } = "";
    public bool Active { get; private set; }
    public NotificationTemplate(Restaurant restaurant, NotificationKind kind, ConsentType channel)
    {
        SetTenant(restaurant.TenantId);
        RestaurantId = restaurant.Id;
        Kind = kind;
        Channel = channel;
    }
    public void Edit(string subject, string body, bool active)
    {
        Subject = subject;
        Body = body;
        Active = active;
        MarkUpdated();
    }
}

public sealed class Notification : TenantBaseEntity
{
    private Notification() { }
    public Guid? CustomerId { get; private set; }
    public Guid? ReferenceId { get; private set; }
    public NotificationKind Kind { get; private set; }
    public ConsentType Channel { get; private set; }
    public DateTime ScheduledUtc { get; private set; }
    public string IdempotencyKey { get; private set; } = "";
    public string Occurrence { get; private set; } = "";
    public bool Finished { get; private set; }
    public Notification(Guid tenant, Guid? customer, Guid? reference, NotificationKind kind, ConsentType channel,
        string occurrence, DateTime due)
    {
        SetTenant(tenant);
        CustomerId = customer;
        ReferenceId = reference;
        Kind = kind;
        Channel = channel;
        ScheduledUtc = due;
        Occurrence = occurrence;
        IdempotencyKey = $"{customer}:{kind}:{channel}:{occurrence}";
    }
    public void Finish() => Finished = true;
    public void Reschedule(DateTime due) => ScheduledUtc = due;
}

public sealed class PhoneChallenge : TenantBaseEntity
{
    private PhoneChallenge() { }
    public Guid TableId { get; private set; }
    public string PhoneHash { get; private set; } = "";
    public string CodeHash { get; private set; } = "";
    public DateTime ExpiresUtc { get; private set; }
    public int Attempts { get; private set; }
    public bool Consumed { get; private set; }
    public static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public PhoneChallenge(Guid tenant, Guid table, string phone, string code, DateTime now)
    {
        SetTenant(tenant);
        TableId = table;
        PhoneHash = Digest(phone);
        CreatedAtUtc = now;
        ExpiresUtc = now.AddMinutes(5);
        CodeHash = Convert.ToHexString(Hash(code));
    }
    private byte[] Hash(string code) => Rfc2898DeriveBytes.Pbkdf2(code, Id.ToByteArray(), 100000, HashAlgorithmName.SHA256, 32);
    public bool Verify(string code, DateTime now)
    {
        if (Consumed || Attempts >= 5 || now >= ExpiresUtc) return false;
        Attempts++;
        Consumed = code.Length == 6 && CryptographicOperations.FixedTimeEquals(Hash(code), Convert.FromHexString(CodeHash));
        return Consumed;
    }
    public void Invalidate() => Consumed = true;
}

public sealed partial class Restaurant
{
    public DateOnly? LastMessagingScan { get; private set; }
    public void CompleteMessagingScan(DateOnly date) => LastMessagingScan = date;
    public string TimeZoneId { get; private set; } = "UTC";
    public bool WelcomeEnabled { get; private set; } = true;
    public bool ReviewEnabled { get; private set; } = true;
    public bool BirthdayEnabled { get; private set; } = true;
    public bool ReminderEnabled { get; private set; } = true;
    public int SendHour { get; private set; } = 10;
    public int QuietStart { get; private set; } = 21;
    public int QuietEnd { get; private set; } = 8;
    public int WeeklyCap { get; private set; } = 6;
    public int ReviewDelayMinutes { get; private set; } = 30;
    public string BirthdayRewardTitle { get; private set; } = "Birthday treat";
    public int BirthdayRewardValidDays { get; private set; } = 14;
    public string? SmsSender { get; private set; }
    public bool RequirePhoneVerification { get; private set; }
    public MessagingSettings Messaging() => new(TimeZoneId, WelcomeEnabled, ReviewEnabled, BirthdayEnabled,
        ReminderEnabled, SendHour, QuietStart, QuietEnd, WeeklyCap, ReviewDelayMinutes, BirthdayRewardTitle,
        BirthdayRewardValidDays, SmsSender, RequirePhoneVerification, BirthdayLeadDays, RewardReminderDaysBeforeExpiry);
    public void ConfigureMessaging(MessagingSettings settings)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(settings.TimeZoneId, out _) ||
            (settings.TimeZoneId != "UTC" && !TimeZoneInfo.TryConvertIanaIdToWindowsId(settings.TimeZoneId, out _)))
            throw new DomainException("Choose an IANA time zone.");
        if (settings.SendHour is < 0 or > 23 || settings.QuietStart is < 0 or > 23 || settings.QuietEnd is < 0 or > 23 ||
            settings.WeeklyCap is < 0 or > 100 || settings.ReviewDelayMinutes is < 0 or > 10080 ||
            settings.BirthdayRewardValidDays is < 1 or > 365 || settings.BirthdayLeadDays is < 0 or > 365 ||
            settings.RewardReminderDaysBeforeExpiry is < 0 or > 365 ||
            string.IsNullOrWhiteSpace(settings.BirthdayRewardTitle) || settings.BirthdayRewardTitle.Length > 100)
            throw new DomainException("Check the hours, limits and birthday reward.");
        if (!string.IsNullOrWhiteSpace(settings.SmsSender) && !ValidSender(settings.SmsSender))
            throw new DomainException("Use up to 11 letters and digits including at least one letter.");
        TimeZoneId = settings.TimeZoneId;
        WelcomeEnabled = settings.WelcomeEnabled;
        ReviewEnabled = settings.ReviewEnabled;
        BirthdayEnabled = settings.BirthdayEnabled;
        ReminderEnabled = settings.ReminderEnabled;
        SendHour = settings.SendHour;
        QuietStart = settings.QuietStart;
        QuietEnd = settings.QuietEnd;
        WeeklyCap = settings.WeeklyCap;
        ReviewDelayMinutes = settings.ReviewDelayMinutes;
        BirthdayRewardTitle = settings.BirthdayRewardTitle.Trim();
        BirthdayRewardValidDays = settings.BirthdayRewardValidDays;
        SmsSender = string.IsNullOrWhiteSpace(settings.SmsSender) ? null : settings.SmsSender;
        RequirePhoneVerification = settings.RequirePhoneVerification;
        BirthdayLeadDays = settings.BirthdayLeadDays;
        RewardReminderDaysBeforeExpiry = settings.RewardReminderDaysBeforeExpiry;
        MarkUpdated();
    }
    public static bool ValidSender(string sender) => sender.Length is > 0 and <= 11 &&
        sender.All(char.IsAsciiLetterOrDigit) && sender.Any(char.IsAsciiLetter);
}

public record MessagingSettings(string TimeZoneId, bool WelcomeEnabled, bool ReviewEnabled, bool BirthdayEnabled,
    bool ReminderEnabled, int SendHour, int QuietStart, int QuietEnd, int WeeklyCap, int ReviewDelayMinutes,
    string BirthdayRewardTitle, int BirthdayRewardValidDays, string? SmsSender, bool RequirePhoneVerification,
    int BirthdayLeadDays, int RewardReminderDaysBeforeExpiry);
