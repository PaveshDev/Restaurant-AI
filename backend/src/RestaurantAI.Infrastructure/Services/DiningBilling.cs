using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Infrastructure.Services;

public sealed partial class DiningService
{
    public record Rates(decimal Service, decimal Tax);
    public record Rule(string Title, decimal Percent, Guid? FreeItem);
    public record Drawer(decimal Amount, Guid? ShiftId);
    public record Selection(Guid? Ticket, string? Code);
    public record Tender(Selection Selection, Guid ShiftId, string Version, decimal Cash, decimal Card);
    public record Refund(string Reason, Guid ShiftId);
    public record ReceiptLine(int Number, string Name, decimal UnitPrice, int Quantity);
    public record Receipt(string Restaurant, string Table, string Currency, ReceiptLine[] Lines,
        string? Offer, decimal ServicePercent, decimal TaxPercent, Charges Amounts);
    static void Amount(decimal amount)
    {
        if (amount < 0 || amount > 999999999 || Charges.Round(amount) != amount)
            throw new DomainException("Enter a non-negative amount with up to two decimal places.");
    }

    public Task<bool> Configure(Rates input) => messages.Locked(async () =>
    {
        var r = await messages.RestaurantAsync(Ct);
        Amount(input.Service);
        Amount(input.Tax);
        Charges.Calculate(0, 0, input.Service, input.Tax);
        r.ServicePercent = input.Service;
        r.TaxPercent = input.Tax;
        return true;
    }, Ct);

    public Task<bool> Map(Rule input) => messages.Locked(async () =>
    {
        var title = input.Title.Trim();
        if (title.Length is < 1 or > 200 || input.Percent is < 0 or > 100 || input.FreeItem != null && input.Percent != 0)
            throw new DomainException("Choose an offer title and one discount type.");
        if (input.FreeItem != null && !await db.MenuItems.AnyAsync(x => x.Id == input.FreeItem, Ct))
            throw new DomainException("Unknown dish.");
        var rule = await db.Set<Benefit>().SingleOrDefaultAsync(x => x.Title == title, Ct);
        if (rule == null) db.Add(rule = new Benefit(scope.TenantId!.Value, title));
        rule.Percent = input.Percent;
        rule.FreeItem = input.FreeItem;
        return true;
    }, Ct);

    public Task<Guid> DrawerChange(Drawer input) => messages.Locked(async () =>
    {
        await RequireCashier();
        Amount(input.Amount);
        var current = await db.Set<TillShift>().SingleOrDefaultAsync(x => x.ClosedUtc == null, Ct);
        if (current?.Id != input.ShiftId) throw new ConflictException("Shift changed. Refresh the cashier.");
        if (current == null)
            db.Add(current = new TillShift(scope.TenantId!.Value, Actor, input.Amount));
        else
        {
            current.Counted = input.Amount;
            current.ClosedBy = Actor;
            current.ClosedUtc = messages.Now;
        }
        return current.Id;
    }, Ct);

    public async Task<object> Register()
    {
        await RequireCashier();
        var shifts = await db.Set<TillShift>().OrderByDescending(x => x.CreatedAtUtc).Take(14).ToListAsync(Ct);
        var ids = shifts.Select(s => s.Id).ToArray();
        var entries = await db.Set<Bill>().Where(b => ids.Contains(b.ShiftId) ||
            b.RefundShiftId.HasValue && ids.Contains(b.RefundShiftId.Value))
            .Select(b => new { b.ShiftId, b.RefundShiftId, b.Cash, b.Card }).ToListAsync(Ct);
        var recent = await db.Set<Bill>().OrderByDescending(b => b.CreatedAtUtc).Take(100).ToListAsync(Ct);
        return new {
            shifts = shifts.Select(s => {
                var sales = entries.Where(b => b.ShiftId == s.Id).ToList();
                var refunds = entries.Where(b => b.RefundShiftId == s.Id).ToList();
                var cash = sales.Sum(b => b.Cash) - refunds.Sum(b => b.Cash);
                var card = sales.Sum(b => b.Card) - refunds.Sum(b => b.Card);
                var expected = s.Opening + cash;
                return new { s.Id, s.CreatedAtUtc, s.ClosedUtc, s.Opening, s.Counted, expected, cash, card,
                    variance = s.Counted - expected, count = sales.Count, refunds = refunds.Sum(b => b.Cash + b.Card) };
            }),
            recent = recent.Select(b => new { b.Id, b.CreatedAtUtc, b.Cash, b.Card, b.RefundedUtc, b.RefundReason,
                receipt = JsonSerializer.Deserialize<Receipt>(b.Snapshot) }),
            rules = await db.Set<Benefit>().Select(x => new { x.Title, x.Percent, x.FreeItem }).ToListAsync(Ct),
            dishes = await db.MenuItems.Select(x => new { x.Id, x.Name }).ToListAsync(Ct)
        };
    }

    async Task<(Receipt Receipt, CustomerReward? Reward, string Version)> Price(List<Order> orders, Selection input)
    {
        if (orders.Count == 0 || orders.Any(o => o.PaidUtc != null)) throw new ConflictException("Check outstanding tickets.");
        var r = await messages.RestaurantAsync(Ct);
        if (orders.Any(x => x.Currency != r.Currency)) throw new DomainException("Mixed currencies cannot be combined.");
        CustomerReward? reward = null;
        decimal discount = 0;
        if (!string.IsNullOrWhiteSpace(input.Code))
        {
            var ticket = orders.SingleOrDefault(o => o.Id == input.Ticket);
            if (ticket?.CustomerId == null) throw new DomainException("Choose the linked guest's ticket.");
            var code = input.Code.Trim().ToUpperInvariant();
            reward = await db.CustomerRewards.SingleOrDefaultAsync(x => x.CustomerId == ticket.CustomerId &&
                x.Code == code && x.Status == RewardStatus.Active && x.ExpiresAtUtc > messages.Now, Ct)
                ?? throw new DomainException("Check reward code, customer and expiry.");
            var rule = await db.Set<Benefit>().SingleOrDefaultAsync(x => x.Title == reward.Title, Ct)
                ?? throw new DomainException("A manager must set the bill discount for this offer first.");
            discount = rule.FreeItem.HasValue
                ? ticket.Items.SingleOrDefault(x => x.MenuItemId == rule.FreeItem)?.UnitPrice ?? 0
                : Charges.Round(ticket.Total * rule.Percent / 100);
            if (discount <= 0) throw new DomainException("This offer has no eligible discount on that ticket.");
        }
        var amounts = Charges.Calculate(orders.Sum(o => o.Total), discount, r.ServicePercent, r.TaxPercent);
        var receipt = new Receipt(r.Name, orders[0].TableLabel, r.Currency,
            orders.SelectMany(o => o.Items.OrderBy(i => i.Id).Select(i =>
                new ReceiptLine(o.OrderNumber, i.Name, i.UnitPrice, i.Quantity))).ToArray(),
            reward?.Title, r.ServicePercent, r.TaxPercent, amounts);
        var version = JsonSerializer.Serialize(new { receipt, input.Ticket, reward = reward?.Id,
            tickets = orders.Select(o => new { o.Id, o.CustomerId, o.Status }) });
        return (receipt, reward, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(version))));
    }

    public async Task<object> Quote(Guid id, Selection input)
    {
        await RequireCashier();
        await Seat(id);
        var quote = await Price(await Tickets(id).ToListAsync(Ct), input);
        return new { quote.Receipt, quote.Version };
    }

    async Task RequireShift(Guid id)
    {
        if (!await db.Set<TillShift>().AnyAsync(s => s.Id == id && s.ClosedUtc == null, Ct))
            throw new ConflictException("Open a shift or refresh the cashier.");
    }
    public async Task<Guid> Settle(Guid id, Tender input)
    {
        List<Order> completed = [];
        var result = await messages.Locked(async () =>
        {
        await RequireCashier();
        var seat = await Seat(id);
        await RequireShift(input.ShiftId);
        var orders = await Tickets(id).ToListAsync(Ct);
        if (orders.Any(o => o.Status is not (OrderStatus.Served or OrderStatus.Completed)))
            throw new DomainException("Mark every ticket served before taking payment.");
        var quote = await Price(orders, input.Selection);
        if (input.Version != quote.Version) throw new ConflictException("Bill changed. Review a fresh bill.");
        Amount(input.Cash);
        Amount(input.Card);
        if (input.Cash + input.Card != quote.Receipt.Amounts.Total) throw new DomainException("Cash and card must equal the bill.");
        if (quote.Reward != null)
        {
            await loyalty.ApplyReward(quote.Reward.Id, new(input.Selection.Ticket, null));
            await db.SaveChangesAsync(Ct);
        }
        foreach (var order in orders)
        {
            var basis = order.Total - (input.Selection.Ticket == order.Id ? quote.Receipt.Amounts.Discount : 0);
            await loyalty.Credit(order, basis);
            if (order.Status == OrderStatus.Served) order.Change(OrderStatus.Completed, Actor);
            // Make a newly created account visible to the next round in this transaction.
            await db.SaveChangesAsync(Ct);
        }
        seat.ClosedUtc = messages.Now;
        var bill = new Bill(seat, input.ShiftId, Actor, input.Cash, input.Card,
            JsonSerializer.Serialize(quote.Receipt), quote.Reward?.Id);
        db.Add(bill);
        completed = orders;
        return bill.Id;
        }, Ct);
        foreach (var order in completed) await notifier.Publish(order, false);
        return result;
    }

    public Task<bool> ReturnBill(Guid id, Refund input) => messages.Locked(async () =>
    {
        await RequireShift(input.ShiftId);
        var bill = await db.Set<Bill>().SingleOrDefaultAsync(x => x.Id == id, Ct);
        if (bill == null || bill.RefundedUtc != null) throw new ConflictException("Receipt unavailable or already refunded.");
        if (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Length > 300)
            throw new DomainException("Enter a refund reason up to 300 characters.");
        var orders = await Tickets(bill.SeatingId).ToListAsync(Ct);
        var ids = orders.Select(o => o.Id).ToArray();
        var credits = await db.Set<LoyaltyTransaction>().Where(x =>
            x.Kind == "Earn" && ids.Contains(x.Reference) || x.Kind == "Bonus" && x.Reference == bill.RewardId).ToListAsync(Ct);
        foreach (var credit in credits)
            if (!await db.Set<LoyaltyTransaction>().AnyAsync(x => x.Kind == "Reverse" && x.Reference == credit.Id, Ct))
                await loyalty.ReverseEntry(credit, input.Reason.Trim());
        foreach (var order in orders) order.RefundedUtc = messages.Now;
        bill.RefundedUtc = messages.Now;
        bill.RefundShiftId = input.ShiftId;
        bill.RefundedBy = Actor;
        bill.RefundReason = input.Reason.Trim();
        return true;
    }, Ct);
}
