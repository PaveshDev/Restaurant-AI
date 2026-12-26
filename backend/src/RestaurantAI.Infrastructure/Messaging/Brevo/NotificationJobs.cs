using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RestaurantAI.Application.Features.Notifications;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Messaging.Brevo;

public sealed class LifecycleScheduler(ITenantContext scope, NotificationService service,
    ILogger<LifecycleScheduler> logger, IBackgroundJobClient? jobs = null) : INotificationScheduler
{
    public Task ScheduleWelcomeOfferAsync(Guid tenantId, Guid customerId, Guid rewardId, CancellationToken cancellationToken = default)
        => Enqueue(tenantId, customerId, rewardId, NotificationKind.Welcome, cancellationToken);

    public Task ScheduleReviewAsync(Guid tenantId, Guid orderId, CancellationToken cancellationToken = default)
        => Enqueue(tenantId, null, orderId, NotificationKind.ReviewInvitation, cancellationToken);

    private async Task Enqueue(Guid tenantId, Guid? customer, Guid reference, NotificationKind kind, CancellationToken ct)
    {
        scope.SetTenant(tenantId);
        var r = await service.RestaurantAsync(ct);
        if (kind == NotificationKind.ReviewInvitation)
            customer = await service.OrderCustomer(reference, ct);
        var due = service.Now.AddMinutes(kind == NotificationKind.Welcome ? 0 : r.ReviewDelayMinutes);
        var ids = await service.Locked(async () =>
        {
            var list = new List<(Guid Id, ConsentType Channel)>();
            foreach (var channel in Templates.Channels)
            {
                var id = await service.Queue(customer, reference, kind, channel,
                    (kind == NotificationKind.Welcome ? customer!.Value : reference).ToString(), due, ct);
                list.Add((id, channel));
            }
            return list;
        }, ct);
        foreach (var (id, channel) in ids)
        {
            try
            {
                // Commit the durable queue first. Start the requested welcome email now,
                // leaving failed wake-ups and scheduled retries to the recovery scanner.
                if (kind == NotificationKind.Welcome && channel == ConsentType.MarketingEmail && !service.DryRun)
                {
                    await service.Dispatch(id, ct);
                    continue;
                }
                if (jobs == null) continue;
                if (due > service.Now) jobs.Schedule<NotificationJobs>(j => j.Deliver(tenantId, id, CancellationToken.None), new DateTimeOffset(due));
                else jobs.Enqueue<NotificationJobs>(j => j.Deliver(tenantId, id, CancellationToken.None));
            }
            catch (Exception ex)
            {
                logger.LogWarning("Queue wake-up failed for {Id} ({ErrorType}). Scanner will recover.", id, ex.GetType().Name);
            }
        }
    }
}

public sealed class TenantScanner(ApplicationDbContext db, IBackgroundJobClient jobs)
{
    public async Task Scan(CancellationToken ct)
    {
        var ids = await db.Tenants.Where(t => t.Status == TenantStatus.Trial || t.Status == TenantStatus.Active)
            .Select(t => t.Id).ToListAsync(ct);
        foreach (var id in ids)
            jobs.Enqueue<NotificationJobs>(j => j.RunTenant(id, CancellationToken.None));
    }
}

public sealed class NotificationJobs(ApplicationDbContext db, ITenantContext scope, NotificationService service,
    BirthdayService birthdays, RewardReminderService reminders, RewardExpiryService expiry)
{
    [AutomaticRetry(Attempts = 2)]
    public async Task RunTenant(Guid tenantId, CancellationToken ct)
    {
        if (!await db.Tenants.AnyAsync(t => t.Id == tenantId && (t.Status == TenantStatus.Active || t.Status == TenantStatus.Trial), ct)) return;
        scope.SetTenant(tenantId);
        var r = await service.RestaurantAsync(ct);
        if (service.SandboxWelcomeOnly)
        {
            if (r.Slug != service.SandboxRestaurant || string.IsNullOrWhiteSpace(service.SandboxEmail)) return;
            var dueAt = service.Now;
            var phone = service.SandboxPhone;
            var smsEnabled = !string.IsNullOrWhiteSpace(phone);
            var pending = await db.Notifications.Where(n => !n.Finished && n.ScheduledUtc <= dueAt &&
                n.Kind == NotificationKind.Welcome && db.Customers.Any(c => c.Id == n.CustomerId &&
                    (n.Channel == ConsentType.MarketingEmail && c.Email == service.SandboxEmail ||
                     smsEnabled && n.Channel == ConsentType.MarketingSms && c.Phone == phone)))
                .Select(n => n.Id).ToListAsync(ct);
            foreach (var id in pending) await service.Dispatch(id, ct);
            return;
        }
        if (service.WelcomeEmailOnlyFromUtc is { } start)
        {
            var dueAt = service.Now;
            var pending = await db.Notifications.Where(n => !n.Finished && n.ScheduledUtc <= dueAt &&
                n.CreatedAtUtc >= start && n.Kind == NotificationKind.Welcome && n.Channel == ConsentType.MarketingEmail)
                .OrderBy(n => n.ScheduledUtc).Select(n => n.Id).Take(500).ToListAsync(ct);
            foreach (var id in pending) await service.Dispatch(id, ct);
            return;
        }
        var local = NotificationService.Local(r, service.Now);
        var day = DateOnly.FromDateTime(local);
        if (local.Hour >= r.SendHour && r.LastMessagingScan != day)
        {
            await expiry.Expire(service.Now, ct);
            await birthdays.Issue(r, day, ct);

            r.CompleteMessagingScan(day);
            await db.SaveChangesAsync(ct);
        }
        await reminders.Schedule(r, day, ct);
        var now = service.Now;
        var due = await db.Notifications.Where(n => !n.Finished && n.ScheduledUtc <= now)
            .OrderBy(n => n.ScheduledUtc).Select(n => n.Id).Take(500).ToListAsync(ct);
        foreach (var id in due) await service.Dispatch(id, ct);
    }

    [AutomaticRetry(Attempts = 2)]
    public async Task Deliver(Guid tenantId, Guid id, CancellationToken ct)
    {
        scope.SetTenant(tenantId);
        if (await db.Notifications.AnyAsync(n => n.Id == id, ct)) await service.Dispatch(id, ct);
    }
}

public sealed class BirthdayService(ApplicationDbContext db, NotificationService service, IRewardCodeGenerator codes)
{
    public async Task Issue(Restaurant r, DateOnly today, CancellationToken ct)
    {
        if (!r.BirthdayEnabled) return;
        var (target, leapDay) = NotificationCalendar.BirthdayWindow(today, r.BirthdayLeadDays);
        var customers = await db.Customers.AsNoTracking().Where(c => c.Birthday.HasValue &&
            c.Birthday.Value.Month == target.Month &&
            (c.Birthday.Value.Day == target.Day || (leapDay && c.Birthday.Value.Day == 29)) &&
            !c.Rewards.Any(x => x.BirthdayYear == target.Year)).Select(c => c.Id).ToListAsync(ct);
        foreach (var customer in customers)
        {
            await service.Locked(async () =>
            {
                if (await db.CustomerRewards.AnyAsync(x => x.CustomerId == customer && x.BirthdayYear == target.Year, ct)) return false;
                var now = service.Now;
                var reward = new CustomerReward(r.TenantId, customer, RewardType.Birthday, r.BirthdayRewardTitle,
                    codes.GenerateCode(r.Slug), now, now.AddDays(r.BirthdayRewardValidDays));
                reward.SetBirthdayYear(target.Year);
                db.CustomerRewards.Add(reward);
                foreach (var channel in Templates.Channels)
                    await service.Queue(customer, reward.Id, NotificationKind.Birthday, channel, target.Year.ToString(), now, ct);
                return true;
            }, ct);
        }
    }
}

public sealed class RewardReminderService(ApplicationDbContext db, NotificationService service)
{
    public async Task Schedule(Restaurant r, DateOnly today, CancellationToken ct)
    {
        if (!r.ReminderEnabled) return;
        var date = today.AddDays(r.RewardReminderDaysBeforeExpiry);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(r.TimeZoneId);
        var start = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), zone);
        var end = TimeZoneInfo.ConvertTimeToUtc(date.AddDays(4).ToDateTime(TimeOnly.MinValue), zone);
        var rewards = await db.CustomerRewards.AsNoTracking().Where(x => x.Status == RewardStatus.Active &&
            x.RedeemedAtUtc == null && x.ExpiresAtUtc >= start && x.ExpiresAtUtc < end && x.ExpiresAtUtc > service.Now)
            .Where(x => !db.Notifications.Any(n => n.Kind == NotificationKind.Expiry && n.ReferenceId == x.Id))
            .Select(x => new { x.CustomerId, x.Id, x.ExpiresAtUtc, x.Customer!.Phone }).ToListAsync(ct);
        foreach (var reward in rewards)
        {
            var planned = DateOnly.FromDateTime(NotificationService.Local(r,reward.ExpiresAtUtc)).AddDays(-r.RewardReminderDaysBeforeExpiry);
            var sms = NotificationCalendar.ReminderSlot(r,reward.Phone,planned);
            var emailLocal = planned.ToDateTime(new TimeOnly(r.SendHour,0));
            while (zone.IsInvalidTime(emailLocal)) emailLocal = emailLocal.AddMinutes(30);
            var email = TimeZoneInfo.ConvertTimeToUtc(emailLocal,zone);
            await service.Locked(async () =>
            {
                await service.Queue(reward.CustomerId,reward.Id,NotificationKind.Expiry,ConsentType.MarketingEmail,
                    reward.Id.ToString(),email,ct);
                if (sms.HasValue)
                    await service.Queue(reward.CustomerId,reward.Id,NotificationKind.Expiry,ConsentType.MarketingSms,
                        reward.Id.ToString(),sms.Value,ct);
                return true;
            }, ct);
        }
    }
}

public sealed class RewardExpiryService(ApplicationDbContext db)
{
    public async Task Expire(DateTime now, CancellationToken ct)
    {
        var rewards = await db.CustomerRewards.Where(x => x.Status == RewardStatus.Active && x.ExpiresAtUtc <= now).ToListAsync(ct);
        foreach (var reward in rewards) reward.Expire(now);
        await db.SaveChangesAsync(ct);
    }
}
