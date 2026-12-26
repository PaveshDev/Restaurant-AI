using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Messaging.Brevo;

public sealed class NotificationPreferences(ApplicationDbContext db, ITenantContext scope, NotificationService service)
{
    private async Task<NotificationLog> Resolve(string token, CancellationToken ct)
    {
        var log = await db.NotificationLogs.IgnoreQueryFilters().SingleOrDefaultAsync(n =>
            n.UnsubscribeToken == token && n.Kind != NotificationKind.PhoneVerificationCode, ct)
            ?? throw new NotFoundException("Link unavailable.");
        scope.SetTenant(log.TenantId);
        return log;
    }

    public async Task<string> Name(string token, CancellationToken ct)
    {
        await Resolve(token, ct);
        return (await service.RestaurantAsync(ct)).Name;
    }

    public async Task Unsubscribe(string token, CancellationToken ct)
    {
        var log = await Resolve(token, ct);
        await Apply(log, NotificationState.Unsubscribed, "Unsubscribe", true, ct);
    }

    public async Task Webhook(string id, string eventName, CancellationToken ct)
    {
        var logs = await db.NotificationLogs.IgnoreQueryFilters().Where(l => l.ProviderMessageId == id).Take(2).ToListAsync(ct);
        if (logs.Count != 1) return;
        var log = logs.Single();
        scope.SetTenant(log.TenantId);
        var state = eventName.Replace("_", "").Replace("-", "").ToLowerInvariant() switch
        {
            "delivered" => NotificationState.Delivered,
            "hardbounce" or "invalid" or "invalidemail" => NotificationState.Bounced,
            "spam" or "complaint" or "unsubscribe" or "unsubscribed" or "stop" => NotificationState.Unsubscribed,
            "blocked" or "softbounce" or "error" or "failed" => NotificationState.Failed,
            _ => (NotificationState?)null
        };
        if (state.HasValue)
            await Apply(log, state.Value, "Webhook", state is NotificationState.Bounced or NotificationState.Unsubscribed, ct);
    }

    private Task<bool> Apply(NotificationLog log, NotificationState state, string source, bool suppress, CancellationToken ct) =>
        service.Locked(async () =>
        {
            await db.Entry(log).ReloadAsync(ct);
            if (log.Suppressed || log.State == state || (log.State == NotificationState.Delivered && !suppress)) return false;
            log.Outcome(state, source, suppress);
            if (suppress && log.CustomerId is Guid customer)
                db.CustomerConsents.Add(new CustomerConsent(log.TenantId, customer, log.Channel, false,
                    service.Now, "v1", "Stop offers on this channel", source, null));
            return true;
        }, ct);
}
