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

public sealed class InsightsService(ApplicationDbContext db, NotificationService messages)
{
    public async Task<Summary> Report(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (from.Year < 1900 || to.Year > 9900 || to < from || to.DayNumber - from.DayNumber > 365)
            throw new DomainException("Select up to 366 days.");
        var r = await messages.RestaurantAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(r.TimeZoneId);
        DateTime Midnight(DateOnly date) => TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue),zone);
        var start = Midnight(from);
        var end = Midnight(to.AddDays(1));
        var guests = db.Customers.Where(x => x.FirstSeenAtUtc >= start && x.FirstSeenAtUtc < end);
        var count = await guests.CountAsync();
        async Task<decimal> Rate(ConsentType type)
        {
            if (count == 0) return 0;
            var consented = await guests.CountAsync(x => x.Consents.Where(c => c.ConsentType == type && c.ConsentedAtUtc < end)
                .OrderByDescending(c => c.ConsentedAtUtc).ThenBy(c => c.Granted).Select(c => c.Granted).FirstOrDefault());
            return Math.Round(100m * consented / count,1);
        }
        var paid = await db.Orders.Where(x => x.PaidUtc >= start && x.PaidUtc < end)
            .Select(x => new { x.CustomerId, x.Total, x.SeatingId, At = x.PaidUtc!.Value }).ToListAsync();
        var bills = await db.Set<Bill>().Where(b => b.CreatedAtUtc >= start && b.CreatedAtUtc < end ||
            b.RefundedUtc >= start && b.RefundedUtc < end).ToListAsync(ct);
        var sales = bills.Where(b => b.CreatedAtUtc >= start && b.CreatedAtUtc < end).ToList();
        var seats = sales.Select(b => b.SeatingId).ToArray();
        var refunds = bills.Where(b => b.RefundedUtc >= start && b.RefundedUtc < end).Sum(b => b.Cash + b.Card);
        var redeemed = await db.CustomerRewards.Where(x => x.Status == RewardStatus.Redeemed && x.RedeemedAtUtc >= start && x.RedeemedAtUtc < end)
            .Select(x => new { x.CustomerId, At = x.RedeemedAtUtc!.Value }).ToListAsync();
        var visits = await db.Orders.Where(o => o.CustomerId.HasValue && o.PaidUtc < end && o.RefundedUtc == null)
            .Select(o => new { Customer = o.CustomerId!.Value, Visit = o.SeatingId ?? o.Id, o.PaidUtc }).ToListAsync(ct);
        var returning = visits.GroupBy(x => x.Customer)
            .Count(g => g.Any(x => x.PaidUtc >= start) && g.Select(x => x.Visit).Distinct().Take(2).Count() == 2);
        var logs = db.NotificationLogs.Where(x => x.CreatedAtUtc >= start && x.CreatedAtUtc < end);
        var window = start.AddDays(-r.AttributionDays);
        var sent = (await db.NotificationLogs.Where(x => x.SentAtUtc >= window && x.SentAtUtc < end &&
            x.CustomerId != null && (x.Kind == NotificationKind.Birthday || x.Kind == NotificationKind.Expiry) &&
            (x.State == NotificationState.Sent || x.State == NotificationState.Delivered))
            .Select(x => new { Id=x.CustomerId!.Value, At=x.SentAtUtc!.Value }).ToListAsync()).ToLookup(x => x.Id);
        var points = db.Set<LoyaltyTransaction>().Where(x => x.CreatedAtUtc >= start && x.CreatedAtUtc < end);
        var referrals = db.Set<Referral>();
        var data = new Dictionary<string,decimal>
        {
            ["New customers"] = count,
            ["New guest SMS consent (%)"] = await Rate(ConsentType.MarketingSms),
            ["New guest email consent (%)"] = await Rate(ConsentType.MarketingEmail),
            ["Returning customers"] = returning,
            ["Paid orders"] = paid.Count,
            ["Paid revenue (" + r.Currency + ")"] = paid.Where(x => !x.SeatingId.HasValue || !seats.Contains(x.SeatingId.Value)).Sum(x => x.Total)
                + sales.Sum(b => b.Cash + b.Card) - refunds,
            ["Refunds (" + r.Currency + ")"] = refunds,
            ["Cashier bills"] = sales.Count,
            ["Rewards issued"] = await db.CustomerRewards.CountAsync(x => x.IssuedAtUtc >= start && x.IssuedAtUtc < end),
            ["Rewards redeemed"] = redeemed.Count,
            ["Rewards expired"] = await db.CustomerRewards.CountAsync(x => x.ExpiresAtUtc >= start && x.ExpiresAtUtc < end &&
                x.ExpiresAtUtc <= DateTime.UtcNow && (x.Status == RewardStatus.Active || x.Status == RewardStatus.Expired)),
            ["Points issued"] = await points.Where(x => x.Kind == "Earn" || x.Kind == "Bonus" || x.Kind == "Signup").SumAsync(x => (long)x.Delta),
            ["Points redeemed"] = -await points.Where(x => x.Kind == "Redeem").SumAsync(x => (long)x.Delta),
            ["Referral invitations sent"] = await logs.CountAsync(x => x.Kind == NotificationKind.ReferralInvitation &&
                (x.State == NotificationState.Sent || x.State == NotificationState.Delivered)),
            ["Referred signups"] = await referrals.CountAsync(x => x.CreatedAtUtc >= start && x.CreatedAtUtc < end),
            ["Qualified referrals"] = await referrals.CountAsync(x => x.QualifiedUtc >= start && x.QualifiedUtc < end),
            [$"Attributed redemptions ({r.AttributionDays} days)"] = redeemed.Count(x =>
                sent[x.CustomerId].Any(m => m.At <= x.At && m.At.AddDays(r.AttributionDays) >= x.At))
        };
        foreach (var result in await logs.GroupBy(x => x.State).Select(g => new {g.Key, Count=g.Count()}).ToListAsync())
            data["Messages " + result.Key] = result.Count;
        return new Summary(r.TimeZoneId, data);
    }

    public record Summary(string TimeZoneId, Dictionary<string, decimal> Data);

    public async Task<byte[]> Export(Guid id)
    {
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.Anonymised);
        if (customer == null) throw new NotFoundException("Customer unavailable.");
        var orders = db.Orders.Where(x => x.CustomerId == id);
        var chats = db.AIConversations.Where(x => x.CustomerId == id || db.CustomerVisits.Any(v => v.CustomerId == id && v.Id == x.CustomerVisitId));
        var export = new
        {
            customer,
            consents = await db.CustomerConsents.AsNoTracking().Where(x => x.CustomerId == id).ToListAsync(),
            visits = await db.CustomerVisits.AsNoTracking().Where(x => x.CustomerId == id)
                .Select(v => new { v.RestaurantTableId, v.RestaurantBranchId, v.VisitedAtUtc }).ToListAsync(),
            rewards = await db.CustomerRewards.AsNoTracking().Where(x => x.CustomerId == id).ToListAsync(),
            ledger = await db.Set<LoyaltyTransaction>().Where(x => x.CustomerId == id).ToListAsync(),
            redemptions = await db.Set<RewardRedemption>().Where(x => x.CustomerId == id).ToListAsync(),
            orders = await orders.Select(x => new { x.OrderNumber,x.CreatedAtUtc,x.Status,x.Instructions,x.Total,x.Currency,x.PaidUtc,
                items=x.Items.Select(i=>new {i.Name,i.Quantity,i.Notes,i.UnitPrice}),x.Feedback }).ToListAsync(),
            messages = await db.NotificationLogs.Where(x => x.CustomerId == id).Select(x => new { x.Channel,x.Kind,x.SentAtUtc,x.State }).ToListAsync(),
            chats = await chats.Select(x => new { x.StartedAtUtc, messages=x.Messages.Select(m=>new { m.Role,m.Content }) }).ToListAsync(),
            referrals = await db.Set<Referral>().Where(x => x.FriendId == id || x.ReferrerId == id)
                .Select(x => new { x.CreatedAtUtc,x.QualifiedUtc, referredByMe=x.ReferrerId == id }).ToListAsync()
        };
        return System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(export);
    }

    public Task<bool> Erase(Guid id, CancellationToken ct) => messages.Locked(async () =>
    {
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == id && !x.Anonymised,ct)
            ?? throw new NotFoundException("Customer unavailable.");
        var phoneHash = PhoneChallenge.Digest(customer.Phone);
        db.PhoneChallenges.RemoveRange(await db.PhoneChallenges.Where(x => x.PhoneHash == phoneHash).ToListAsync(ct));
        customer.Anonymise();
        var account = await db.Set<LoyaltyAccount>().SingleOrDefaultAsync(x => x.CustomerId == id,ct);
        if (account != null) account.Wallet = account.ReferralToken = null;
        foreach (var reward in await db.CustomerRewards.Where(x => x.CustomerId == id).ToListAsync(ct))
        {
            if (reward.Status == RewardStatus.Active) reward.Cancel();
            db.Entry(reward).Property(x => x.Code).CurrentValue = LoyaltyAccount.Token()[..32];
        }
        foreach (var consent in await db.CustomerConsents.Where(x => x.CustomerId == id).ToListAsync(ct))
            db.Entry(consent).Property(x => x.IpAddress).CurrentValue = null;
        foreach (var n in await db.Notifications.Where(x => x.CustomerId == id && !x.Finished).ToListAsync(ct)) n.Finish();
        foreach (var log in await db.NotificationLogs.Where(x => x.CustomerId == id).ToListAsync(ct))
        {
            if (log.State == NotificationState.Queued) log.Outcome(NotificationState.Skipped,"deleted");
            db.Entry(log).Property(x => x.MaskedRecipient).CurrentValue = null;
            db.Entry(log).Property(x => x.UnsubscribeToken).CurrentValue = LoyaltyAccount.Token()[..48];
        }
        var chats = db.AIConversations.Where(x => x.CustomerId == id || db.CustomerVisits.Any(v => v.CustomerId == id && v.Id == x.CustomerVisitId));
        db.AIMessages.RemoveRange(await db.AIMessages.Where(x => chats.Any(c => c.Id == x.AIConversationId)).ToListAsync(ct));
        foreach (var o in await db.Orders.Include(x => x.Items).Include(x => x.History).Include(x => x.Feedback)
            .Where(x => x.CustomerId == id).AsSplitQuery().ToListAsync(ct))
        {
            db.Entry(o).Property(x => x.Instructions).CurrentValue = null;
            db.Entry(o).Property(x => x.TrackingToken).CurrentValue = LoyaltyAccount.Token();
            foreach (var item in o.Items) db.Entry(item).Property(x => x.Notes).CurrentValue = null;
            foreach (var h in o.History) db.Entry(h).Property(x => x.Reason).CurrentValue = null;
            if (o.Feedback != null) db.Entry(o.Feedback).Property(x => x.Comment).CurrentValue = null;
        }
        return true;
    },ct);
}
