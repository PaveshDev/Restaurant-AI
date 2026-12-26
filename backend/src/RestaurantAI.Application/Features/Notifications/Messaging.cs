using System.Net;
using System.Text.RegularExpressions;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Notifications;

public record TemplateDto(string Type, string Channel, string Subject, string Body, bool Active = true);
public record Rendered(string Subject, string Text, string Html, string Encoding, int Segments, string? Unsubscribe,
    string? EmailSenderName = null);
public record Delivery(string Recipient, Rendered Content, string? Sender, bool MarketingSms = false);
public interface ISmsSender { Task<DeliveryResult> SendSms(Delivery delivery, CancellationToken ct); }
public interface IEmailSender { Task<DeliveryResult> SendEmail(Delivery delivery, CancellationToken ct); }

public static class Templates
{
    public static readonly Dictionary<NotificationKind, string> Names = new()
    {
        [NotificationKind.PointsEarned] = "PointsEarned",
        [NotificationKind.Welcome] = "WelcomeReward", [NotificationKind.Birthday] = "BirthdayOffer",
        [NotificationKind.Expiry] = "RewardExpiryReminder", [NotificationKind.ReviewInvitation] = "ReviewInvitation",
        [NotificationKind.ReferralInvitation] = "ReferralInvitation",
        [NotificationKind.PhoneVerificationCode] = "PhoneVerificationCode"
    };
    public static readonly ConsentType[] Channels = [ConsentType.MarketingEmail, ConsentType.MarketingSms];
    public static string ChannelName(ConsentType channel) => channel == ConsentType.MarketingSms ? "Sms" : "Email";
    public static bool IsMarketingSms(NotificationKind kind) =>
        kind is not (NotificationKind.PhoneVerificationCode or NotificationKind.Welcome);
    public static ConsentType Channel(string name) => name switch
    {
        "Sms" => ConsentType.MarketingSms, "Email" => ConsentType.MarketingEmail,
        _ => throw new DomainException("Invalid channel.")
    };
    public static NotificationKind Kind(string name) => Names.ContainsValue(name)
        ? Names.Single(p => p.Value == name).Key : throw new DomainException("Invalid message type.");

    private static readonly Regex Token = new(@"\{\{([A-Za-z]+)\}\}", RegexOptions.Compiled);
    private static readonly string[] Fields = ["customerFirstName", "restaurantName", "rewardTitle", "rewardCode",
        "expiryDate", "reviewLink", "unsubscribeLink", "points"];

    public static TemplateDto Default(NotificationKind kind, ConsentType channel)
    {
        var (subject, body) = kind switch
        {
            NotificationKind.PointsEarned => ("Points earned", "You earned {{points}} points on your paid order."),
            NotificationKind.Welcome => ("Your welcome offer", "{{rewardTitle}}. Code {{rewardCode}}. Valid until {{expiryDate}}."),
            NotificationKind.Birthday => ("Your birthday gift", "Your birthday is coming up! {{rewardTitle}}: {{rewardCode}}. Valid until {{expiryDate}}."),
            NotificationKind.Expiry => ("Your reward expires soon", "{{customerFirstName}}, remember your {{rewardTitle}}. Use {{rewardCode}} by {{expiryDate}}."),
            NotificationKind.ReferralInvitation => ("Bring a friend", "Share this link for {{rewardTitle}}. Earn a discount when your friend visits. {{reviewLink}}"),
            NotificationKind.ReviewInvitation => ("How was your visit?", "Tell us how we did or leave a Google review: {{reviewLink}}"),
            _ => ("Your verification code", "Your verification code is {{rewardCode}}. Expires in 5 minutes.")
        };
        return new(Names[kind], ChannelName(channel), subject, "{{restaurantName}}: " + body);
    }

    public static void Validate(TemplateDto template)
    {
        var kind = Kind(template.Type);
        var channel = Channel(template.Channel);
        if (string.IsNullOrWhiteSpace(template.Body) || template.Body.Length > 1500 || template.Subject == null ||
            template.Subject.Length > 150 || template.Subject.Any(char.IsControl) ||
            channel == ConsentType.MarketingEmail && string.IsNullOrWhiteSpace(template.Subject))
            throw new DomainException("Check the subject and body lengths.");
        var text = template.Subject + template.Body;
        if (channel == ConsentType.MarketingSms && !IsMarketingSms(kind) &&
            (Regex.IsMatch(template.Body, @"\bSTOP\b|\[STOP_CODE\]", RegexOptions.IgnoreCase) ||
             template.Body.Contains("{{unsubscribeLink}}")))
            throw new DomainException("Transactional SMS templates cannot contain opt-out instructions.");
        if (Token.Replace(text, "").IndexOfAny(['{','}']) >= 0 || Token.Matches(text).Any(m => !Fields.Contains(m.Groups[1].Value)))
            throw new DomainException("Unknown or malformed placeholder.");
        if (kind == NotificationKind.PhoneVerificationCode &&
            (Token.Matches(text).Any(m => m.Groups[1].Value is not ("restaurantName" or "rewardCode")) ||
             template.Body.Contains("STOP", StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("Verification templates can only contain restaurant and code fields.");
    }

    public static Rendered Render(TemplateDto template, string restaurant, string name, string title,
        string code, string date, string review, string unsubscribe, string points = "", string? restaurantSlug = null)
    {
        Validate(template);
        var kind = Kind(template.Type);
        var otp = kind == NotificationKind.PhoneVerificationCode;
        var values = new[] { name, restaurant, title, code, date, review, unsubscribe, points };
        string Expand(string value) => Token.Replace(value, m => values[Array.IndexOf(Fields, m.Groups[1].Value)]);
        var text = Expand(template.Body);
        if (!template.Body.Contains("{{restaurantName}}")) text = restaurant + ": " + text;
        if (code.Length > 0 && !template.Body.Contains("{{rewardCode}}")) text += " Code " + code;
        if (date.Length > 0 && !template.Body.Contains("{{expiryDate}}")) text += " Valid until " + date;
        if (review.Length > 0 && !template.Body.Contains("{{reviewLink}}")) text += " " + review;
        var includeOptOut = !otp && (template.Channel != "Sms" || IsMarketingSms(kind));
        if (includeOptOut && !template.Body.Contains("{{unsubscribeLink}}")) text += "\nUnsubscribe: " + unsubscribe;
        if (includeOptOut && template.Channel == "Sms") text += " Reply STOP to [STOP_CODE].";
        var html = WebUtility.HtmlEncode(text).Replace("\n", "<br>");
        foreach (var link in new[] { review, otp ? "" : unsubscribe }.Where(l => l.StartsWith("https://") || l.StartsWith("http://")))
        {
            var escaped = WebUtility.HtmlEncode(link);
            html = html.Replace(escaped, $"<a href=\"{escaped}\">{escaped}</a>");
        }
        var (encoding, segments) = Count(text);
        var lotus = template.Channel == "Email" && restaurantSlug == "lotus-grove-colombo";
        var content = lotus && kind == NotificationKind.Welcome
            ? LotusWelcome.Render(template.Body, name, title, code, date, unsubscribe, html)
            : "<p>" + html + "</p>";
        return new(Expand(template.Subject).ReplaceLineEndings(" "), text, content,
            encoding, template.Channel == "Sms" ? segments : 0, includeOptOut ? unsubscribe : null,
            lotus ? "Lotus Grove Colombo" : null);
    }

    public static (string Encoding, int Segments) Count(string text)
    {
        const string alphabet = "@£$¥èéùìòÇ\nØø\rÅåΔ_ΦΓΛΩΠΨΣΘΞÆæßÉ !\"#¤%&'()*+,-./0123456789:;<=>?¡ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÑÜ§¿abcdefghijklmnopqrstuvwxyzäöñüà";
        const string extension = "^{}\\[~]|€\f";
        var gsm = text.All(c => alphabet.Contains(c) || extension.Contains(c));
        var units = gsm ? text.Length + text.Count(extension.Contains) : text.Length;
        var perPart = gsm ? 153 : 67;
        return (gsm ? "GSM-7" : "Unicode", units <= (gsm ? 160 : 70) ? 1 : (units + perPart - 1) / perPart);
    }
}

public record Gate(bool Enabled, bool Consented, bool Suppressed, bool Transactional, int Hour,
    int QuietStart, int QuietEnd, int WeeklyCount, int WeeklyCap, int Used, int Limit, int Cost, bool Allowed);
public interface INotificationPolicy { string? Block(Gate input); }
public sealed class ConsentGate : INotificationPolicy
{
    public string? Block(Gate g)
    {
        if (!g.Enabled) return "disabled";
        if (!g.Allowed) return "recipient_not_allowed";
        if (g.Suppressed) return "suppressed";
        if (!g.Consented) return "no_consent";
        if (g.Used + g.Cost > g.Limit) return "monthly_quota";
        if (g.Transactional) return null;
        if (g.WeeklyCount >= g.WeeklyCap) return "weekly_cap";
        var quiet = g.QuietStart < g.QuietEnd ? g.Hour >= g.QuietStart && g.Hour < g.QuietEnd
            : g.QuietStart > g.QuietEnd && (g.Hour >= g.QuietStart || g.Hour < g.QuietEnd);
        return quiet ? "quiet_hours" : null;
    }
}
