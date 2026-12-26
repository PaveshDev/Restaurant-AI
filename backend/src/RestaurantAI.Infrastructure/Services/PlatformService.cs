using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Application.Features.Notifications;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Messaging.Brevo;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Services;

public sealed class PlatformService(ApplicationDbContext db, RequestIdentity identity, Hangfire.JobStorage? storage = null)
{
    public void Audit(Guid tenantId, string details) =>
        db.Add(new AdminAction { Actor = identity.Actor, Target = tenantId, Details = details });

    public async Task<object> Overview() => new
    {
        failedJobs = storage?.GetMonitoringApi().FailedCount() ?? 0,
        tenants = await db.Tenants.OrderBy(x => x.Name).Select(x => new {x.Id,x.Name,status=x.Status.ToString(),
            customers = db.Customers.Count(c => c.TenantId == x.Id),
            ai = db.AIUsageLogs.Count(l => l.TenantId == x.Id),
            messages = db.NotificationLogs.Count(l => l.TenantId == x.Id),
            failed = db.NotificationLogs.Count(l => l.TenantId == x.Id && (l.State == NotificationState.Failed || l.State == NotificationState.Unknown))
        }).ToListAsync(),
        plans = await db.SubscriptionPlans.Where(x => x.IsActive).ToListAsync(),
        audit = await db.Set<AdminAction>().OrderByDescending(x => x.CreatedAtUtc).Take(100).ToListAsync()
    };

    public async Task<object> Detail(Guid id)
    {
        var r = await db.Restaurants.FirstOrDefaultAsync(x => x.TenantId == id) ?? throw new NotFoundException("Tenant unavailable.");
        return new { r.Name,r.SmsQuota,r.EmailQuota,r.AiQuota,
            plan = await db.Subscriptions.Where(x => x.TenantId == id).OrderByDescending(x => x.CurrentPeriodStartUtc)
                .Select(x => (Guid?)x.SubscriptionPlanId).FirstOrDefaultAsync() };
    }

    public record Limits(Guid Plan, int Sms, int Email, int Ai, bool Suspended);
    public async Task<bool> Update(Guid id, Limits input)
    {
        if (input.Sms < 0 || input.Email < 0 || input.Ai < 0 || !await db.SubscriptionPlans.AnyAsync(x => x.Id == input.Plan && x.IsActive))
            throw new DomainException("Select a plan and non-negative quotas.");
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == id) ?? throw new NotFoundException("Tenant unavailable.");
        tenant.UpdateStatus(input.Suspended ? TenantStatus.Suspended : TenantStatus.Active);
        var restaurant = await db.Restaurants.FirstAsync(x => x.TenantId == id);
        restaurant.SmsQuota = input.Sms;
        restaurant.EmailQuota = input.Email;
        restaurant.AiQuota = input.Ai;
        var now = DateTime.UtcNow;
        var current = await db.Subscriptions.Where(x => x.TenantId == id && x.CurrentPeriodStartUtc <= now && x.CurrentPeriodEndUtc > now)
            .OrderByDescending(x => x.CurrentPeriodStartUtc).FirstOrDefaultAsync();
        if (current?.SubscriptionPlanId != input.Plan)
            db.Add(new Subscription(id,input.Plan,SubscriptionStatus.Active,now,now.AddYears(1)));
        Audit(id, $"{tenant.Status}, plan {input.Plan}, SMS {input.Sms}, email {input.Email}, AI {input.Ai}");
        await db.SaveChangesAsync();
        return true;
    }
}
