using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RestaurantAI.Application.Features.Notifications;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Messaging.Brevo;

public record Usage(int Sms, int Email, int SmsLimit, int EmailLimit, string Period);
public record SendResult(string Status, string? Reason);
public record DirectMessage(string Recipient, string Code, bool Consent, bool Test);

public sealed class NotificationService(ApplicationDbContext db, ITenantContext tenant, IConfiguration config,
    IHostEnvironment environment, TimeProvider clock, INotificationPolicy policy, ISmsSender sms, IEmailSender email)
{
    public Task<Guid?> OrderCustomer(Guid id, CancellationToken ct) =>
        db.Orders.Where(o => o.Id == id).Select(o => o.CustomerId).SingleAsync(ct);

    public bool DryRun => !config.GetValue<bool>("BREVO_ENABLED") || config.GetValue("Notifications:DryRun", true);
    public bool SandboxWelcomeOnly => config.GetValue<bool>("Notifications:SandboxWelcomeOnly");
    // During the QR rollout, keep historical jobs and other campaigns on hold.
    public DateTime? WelcomeEmailOnlyFromUtc =>
        config.GetValue<DateTimeOffset?>("Notifications:WelcomeEmailOnlyFromUtc")?.UtcDateTime;
    public string? SandboxRestaurant => config["Notifications:SandboxRestaurant"];
    public string? SandboxPhone => config["Notifications:SandboxPhone"];
    public string? SandboxEmail => config["NOTIFICATIONS_ALLOWED_RECIPIENTS"];
    public DateTime Now => clock.GetUtcNow().UtcDateTime;
    public string PublicUrl => (config["BACKEND_URL"] ?? "http://localhost:5000").TrimEnd('/');
    public bool Allowed(string recipient) => (config.GetSection("Notifications:AllowedTestRecipients").Get<string[]>() ?? [])
        .Concat((config["NOTIFICATIONS_ALLOWED_RECIPIENTS"] ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        .Contains(recipient, StringComparer.OrdinalIgnoreCase);

    public async Task<T> Locked<T>(Func<Task<T>> work, CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new TenantAccessException("Tenant required.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql())
        {
            var key = BitConverter.ToInt64(id.ToByteArray());
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})", ct);
        }
        var result = await work();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<Restaurant> RestaurantAsync(CancellationToken ct) =>
        await db.Restaurants.FirstOrDefaultAsync(r => r.IsActive, ct) ?? throw new NotFoundException("Restaurant unavailable.");

    public static DateTime Local(Restaurant r, DateTime now) =>
        NotificationCalendar.Local(r, now);

    public async Task<Usage> UsageAsync(Restaurant r, CancellationToken ct)
    {
        var now = Now;
        var local = Local(r, now);
        var start = TimeZoneInfo.ConvertTimeToUtc(new DateTime(local.Year, local.Month, 1), TimeZoneInfo.FindSystemTimeZoneById(r.TimeZoneId));
        var plan = await db.Subscriptions.Where(s => (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing)
                && s.CurrentPeriodStartUtc <= now && s.CurrentPeriodEndUtc > now)
            .OrderByDescending(s => s.CurrentPeriodStartUtc).Select(s => s.SubscriptionPlan).FirstOrDefaultAsync(ct);
        var used = db.NotificationLogs.Where(n => n.SentAtUtc >= start && n.State != NotificationState.Skipped &&
            n.State != NotificationState.DryRun && n.State != NotificationState.Queued && n.State != NotificationState.Failed && n.State != NotificationState.RateLimited);
        return new(await used.Where(n => n.Channel == ConsentType.MarketingSms).SumAsync(n => n.Segments, ct),
            await used.CountAsync(n => n.Channel == ConsentType.MarketingEmail, ct), r.SmsQuota ?? plan?.MonthlySmsLimit ?? 0,
            r.EmailQuota ?? plan?.MonthlyEmailLimit ?? 0, local.ToString("yyyy-MM"));
    }

    public async Task<Guid> Queue(Guid? customer, Guid? reference, NotificationKind kind, ConsentType channel,
        string occurrence, DateTime due, CancellationToken ct)
    {
        var message = new Notification(tenant.TenantId!.Value, customer, reference, kind, channel, occurrence, due);
        var existing = await db.Notifications.FirstOrDefaultAsync(n => n.IdempotencyKey == message.IdempotencyKey, ct);
        if (existing != null) return existing.Id;
        var log = new NotificationLog(message.TenantId, customer, channel, kind, occurrence);
        log.Queue(message.Id);
        db.Notifications.Add(message);
        db.NotificationLogs.Add(log);
        return message.Id;
    }

    public async Task<TemplateDto> Template(Restaurant r, NotificationKind kind, ConsentType channel, CancellationToken ct)
    {
        var stored = await db.NotificationTemplates.AsNoTracking().SingleOrDefaultAsync(t =>
            t.RestaurantId == r.Id && t.Kind == kind && t.Channel == channel, ct);
        return stored == null ? Templates.Default(kind, channel) :
            new(Templates.Names[kind], Templates.ChannelName(channel), stored.Subject, stored.Body, stored.Active);
    }

    private async Task<bool> Granted(Guid customer, ConsentType channel, CancellationToken ct) =>
        await db.CustomerConsents.Where(c => c.CustomerId == customer && c.ConsentType == channel)
            .OrderByDescending(c => c.ConsentedAtUtc).ThenBy(c => c.Granted).Select(c => c.Granted).FirstOrDefaultAsync(ct);

    public async Task<SendResult> Dispatch(Guid id, CancellationToken ct, DirectMessage? direct = null)
    {
        Delivery? delivery = null;
        var pair = await Locked(async () =>
        {
            var message = await db.Notifications.SingleAsync(n => n.Id == id, ct);
            var log = await db.NotificationLogs.SingleAsync(n => n.NotificationId == id, ct);
            await db.Entry(message).ReloadAsync(ct);
            await db.Entry(log).ReloadAsync(ct);
            if (log.State == NotificationState.Sending && log.SentAtUtc < Now.AddMinutes(-5))
            {
                log.Outcome(NotificationState.Unknown, "interrupted");
                message.Finish();
            }
            if (message.Finished || message.ScheduledUtc > Now || log.State != NotificationState.Queued)
                return (message, log);
            var r = await RestaurantAsync(ct);
            var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == message.CustomerId, ct);
            var isSms = message.Channel == ConsentType.MarketingSms;
            if (WelcomeEmailOnlyFromUtc is { } start && direct == null &&
                (message.Kind != NotificationKind.Welcome || message.Channel != ConsentType.MarketingEmail ||
                 message.CreatedAtUtc < start))
                return (message, log);
            var otp = message.Kind == NotificationKind.PhoneVerificationCode;
            var address = direct?.Recipient ?? (isSms ? customer?.Phone : customer?.Email);
            // Compose runs in Production even for local rehearsals. Never release the general backlog.
            if (SandboxWelcomeOnly && (direct != null || r.Slug != SandboxRestaurant ||
                message.Kind != NotificationKind.Welcome || string.IsNullOrWhiteSpace(address) ||
                !(isSms && address == SandboxPhone || message.Channel == ConsentType.MarketingEmail &&
                    address.Equals(SandboxEmail, StringComparison.OrdinalIgnoreCase))))
                return (message, log);
            var template = await Template(r, message.Kind, message.Channel, ct);
            var link = $"{PublicUrl}/api/public/unsubscribe/{log.UnsubscribeToken}";
            var review = "";
            var title = direct?.Test == true ? "Sample offer" : "";
            var code = direct?.Code ?? "";
            var date = "";
            var points = direct?.Test == true ? "120" : "";
            string? invalid = null;
            if (direct == null && message.Kind == NotificationKind.ReviewInvitation)
            {
                var order = await db.Orders.AsNoTracking().Include(o => o.Feedback)
                    .SingleOrDefaultAsync(o => o.Id == message.ReferenceId && o.CustomerId == message.CustomerId, ct);
                if (order?.Feedback != null) invalid = "already_reviewed";
                else if (order == null || order.Status is not (OrderStatus.Served or OrderStatus.Completed)) invalid = "order_unavailable";
                else review = (config["FRONTEND_URL"] ?? "http://localhost:5173").TrimEnd('/') + "/order/" + order.TrackingToken;
            }
            else if (direct == null && message.Kind == NotificationKind.ReferralInvitation)
            {
                var token = await db.Set<LoyaltyAccount>().Where(x => x.Id == message.ReferenceId && x.CustomerId == message.CustomerId)
                    .Select(x => x.ReferralToken).SingleOrDefaultAsync(ct);
                if (token == null) invalid = "referral_unavailable";
                title = r.FriendOffer;
                review = (config["FRONTEND_URL"] ?? "http://localhost:5173").TrimEnd('/') + "/refer/" + token;
            }
            else if (direct == null && message.Kind == NotificationKind.PointsEarned)
            {
                var entry = await db.Set<LoyaltyTransaction>().FirstOrDefaultAsync(e =>
                    e.Reference == message.ReferenceId && e.CustomerId == message.CustomerId && e.Kind == "Earn", ct);
                if (entry == null || await db.Set<LoyaltyTransaction>().AnyAsync(e => e.Kind == "Reverse" && e.Reference == entry.Id, ct))
                    invalid = "points_reversed";
                else points = entry.Delta.ToString();
            }
            else if (direct == null && !otp)
            {
                var reward = await db.CustomerRewards.AsNoTracking().SingleOrDefaultAsync(x => x.Id == message.ReferenceId &&
                    x.CustomerId == message.CustomerId, ct);
                if (reward == null || reward.Status != RewardStatus.Active || reward.RedeemedAtUtc != null || reward.ExpiresAtUtc <= Now)
                    invalid = "inactive_reward";
                else
                {
                    title = reward.Title;
                    code = reward.Code;
                    date = Local(r, reward.ExpiresAtUtc).ToString("yyyy-MM-dd HH:mm");
                    if (message.Kind == NotificationKind.Expiry &&
                        (Local(r, reward.ExpiresAtUtc).Date < Local(r, Now).Date.AddDays(r.RewardReminderDaysBeforeExpiry)
                         || customer?.LastSeenAtUtc > reward.IssuedAtUtc)) invalid = "reminder_stale";
                }
            }
            var rendered = Templates.Render(template, r.Name, customer?.Name.Split(' ')[0] ?? "Guest",
                title, code, date, review, link, points, r.Slug);
            if (direct?.Test == true)
                rendered = rendered with { Subject = "[Test] " + rendered.Subject, Text = "[Test] " + rendered.Text,
                    Html = "[Test] " + rendered.Html, Segments = isSms ? Templates.Count("[Test] " + rendered.Text).Segments : 0 };
            var usage = await UsageAsync(r, ct);
            var week = Now.AddDays(-7);
            var previous = db.NotificationLogs.Where(l => l.CustomerId == message.CustomerId);
            var suppressed = customer != null && await previous.AnyAsync(l => l.Channel == message.Channel &&
                (l.State == NotificationState.Bounced || (!otp && l.Suppressed)), ct);
            var weekly = await previous.CountAsync(l => l.SentAtUtc >= week && l.Kind != NotificationKind.PhoneVerificationCode &&
                l.State != NotificationState.DryRun && l.State != NotificationState.Queued && l.State != NotificationState.Skipped && l.State != NotificationState.Failed, ct);
            var enabled = template.Active && message.Kind switch
            {
                NotificationKind.Welcome => r.WelcomeEnabled, NotificationKind.Birthday => r.BirthdayEnabled,
                NotificationKind.Expiry => r.ReminderEnabled, NotificationKind.ReviewInvitation => r.ReviewEnabled,
                NotificationKind.ReferralInvitation => r.ReferralLimit > 0,
                NotificationKind.PointsEarned => true,
                _ => r.RequirePhoneVerification
            };
            // Only the requested reward email can use the new signup disclosure.
            // Earlier registrations and all campaigns retain their original consent rules.
            var welcome = direct == null && message.Kind == NotificationKind.Welcome &&
                message.Channel == ConsentType.MarketingEmail && customer != null;
            var requested = welcome && await db.CustomerConsents.AnyAsync(c =>
                c.CustomerId == message.CustomerId && c.ConsentType == ConsentType.TransactionalMessages &&
                c.ConsentTextVersion == ConsentTexts.Version && c.Granted, ct);
            var consent = customer == null ? direct?.Consent == true :
                await Granted(customer.Id, otp || requested ? ConsentType.TransactionalMessages : message.Channel, ct);
            // The sandbox gate above already matched the exact address for this channel.
            var allowed = address != null && (SandboxWelcomeOnly || DryRun || Allowed(address) ||
                (environment.IsProduction() && direct?.Test != true));
            var block = policy.Block(new Gate(enabled, consent, suppressed, otp || welcome, Local(r, Now).Hour,
                r.QuietStart, r.QuietEnd, weekly, r.WeeklyCap, isSms ? usage.Sms : usage.Email,
                isSms ? usage.SmsLimit : usage.EmailLimit, isSms ? rendered.Segments : 1, allowed));
            var reason = invalid ?? (string.IsNullOrWhiteSpace(address) ? "no_recipient" : block);
            if (isSms && !config.GetValue("BREVO_SMS_ENABLED", true)) reason = "sms_disabled";
            if (isSms && reason == "quiet_hours" && message.Kind == NotificationKind.Welcome && direct == null)
            {
                message.Reschedule(Now.AddMinutes(15));
                return (message, log);
            }
            if (!await db.Tenants.AnyAsync(t => t.Id == message.TenantId &&
                (t.Status == TenantStatus.Active || t.Status == TenantStatus.Trial), ct)) reason = "tenant_inactive";
            if (direct == null && (otp || message.CustomerId == null)) reason = "missing_context";
            if (direct == null && isSms && Templates.IsMarketingSms(message.Kind) && address != null &&
                (reason == null || reason == "quiet_hours") && !NotificationCalendar.SmsOpen(r,address,Now))
            {
                message.Reschedule(Now.AddMinutes(15));
                return (message, log);
            }
            if (reason != null)
            {
                log.Outcome(NotificationState.Skipped, reason);
                message.Finish();
                return (message, log);
            }
            var mask = isSms ? "***" + address![Math.Max(0, address!.Length - 2)..] : address![..1] + "***";
            log.Begin(mask, rendered.Segments, rendered.Encoding, Now);
            if (DryRun)
            {
                log.Outcome(NotificationState.DryRun, null);
                message.Finish();
            }
            else delivery = new(address!, rendered, r.SmsSender, isSms && Templates.IsMarketingSms(message.Kind));
            return (message, log);
        }, ct);

        var (message, log) = pair;
        if (delivery != null)
        {
            var isSms = message.Channel == ConsentType.MarketingSms;
            var outcome = isSms ? await sms.SendSms(delivery, ct) : await email.SendEmail(delivery, ct);
            log.Record(outcome.State, outcome.HttpStatus, outcome.MessageId);
            var retryable = outcome.State == NotificationState.RateLimited || (!isSms && outcome.State == NotificationState.Unknown);
            if (retryable && log.Attempts < 3 && direct == null)
            {
                message.Reschedule(Now.AddMinutes(5 * log.Attempts));
                log.Outcome(NotificationState.Queued, "retry_pending");
            }
            else
            {
                message.Finish();
                if (outcome.State != NotificationState.Sent)
                    log.Outcome(outcome.State == NotificationState.Unknown ? NotificationState.Unknown : NotificationState.Failed,
                        outcome.HttpStatus is int status ? $"provider_{status}" : "transport_or_configuration");
            }
            await db.SaveChangesAsync(CancellationToken.None);
        }
        return new(log.State.ToString(), log.Reason);
    }
}
