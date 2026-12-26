using System.Text.Json;
using RestaurantAI.Application.Features.Customers;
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
    public record Selection(Guid? Ticket, string? Code, Dictionary<Guid, string>? Phones = null, string? BillCode = null);
    public record BillLookup(string BillCode);

    public Task<object> ShowBillCode(Guid id, bool manager) => messages.Locked<object>(async () =>
    {
        var seat = await Seat(id);
        Own(seat, manager);
        if (!seat.RequestedUtc.HasValue)
            throw new ConflictException("Request the bill first.");

        // Issue once under the tenant lock. Every device reads the same value until reopen or payment.
        while (seat.BillCode == null)
        {
            var code = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4));
            if (!await Open.AnyAsync(s => s.BillCode == code, Ct)) seat.BillCode = code;
        }
        return new { code = seat.BillCode };
    }, Ct);

    private async Task<Seating> MatchBill(string? code, Guid? expected = null)
    {
        var value = code?.Trim().Replace(" ", "").ToUpperInvariant();
        if (value?.Length != 8) throw new DomainException("Enter the waiter's 8-character bill code.");
        var match = await Open.SingleOrDefaultAsync(s => s.RequestedUtc != null && s.BillCode == value, Ct);
        if (match == null || expected.HasValue && match.Id != expected)
            throw new ConflictException("No open bill matches this code. Ask the waiter to use Show bill code again.");
        return match;
    }

    public async Task<object> FindBill(BillLookup input)
    {
        await RequireCashier();
        var seat = await MatchBill(input.BillCode);
        var quote = await Price(await Tickets(seat.Id).ToListAsync(Ct), new(null, null));
        return new { seat.Id, seat.TableId, seat.RequestedUtc, quote.Receipt, quote.Version, quote.Guests };
    }

    public record MemberSearch(string BillCode, string Prefix);

    public async Task<object> SearchMembers(Guid id, MemberSearch input)
    {
        await RequireCashier();
        await MatchBill(input.BillCode, id);
        var prefix = input.Prefix.Trim().Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "");
        if (prefix.StartsWith("00", StringComparison.Ordinal)) prefix = "+" + prefix[2..];
        var digits = prefix.StartsWith('+') ? prefix[1..] : prefix;
        if (digits.Length is 0 or > 15 || !digits.All(char.IsAsciiDigit))
            throw new DomainException("Enter a phone number.");

        var region = phones.NormalizeCountryCode((await messages.RestaurantAsync(Ct)).DefaultCountryCode);
        // Registered phones use E.164. For example, Sri Lanka's trunk zero represents +94.
        var util = PhoneNumbers.PhoneNumberUtil.GetInstance();
        var country = "+" + util.GetCountryCodeForRegion(region);
        var trunk = util.GetNddPrefixForRegion(region, true) ?? "";
        var local = !prefix.StartsWith('+');
        var search = !local ? prefix : country + (digits.StartsWith(trunk, StringComparison.Ordinal)
            ? digits[trunk.Length..] : digits);
        string? complete = null;
        try { complete = phones.NormalizeToE164(prefix, region); }
        catch (DomainException) { /* A prefix is usually shorter than a valid number. */ }

        var matches = await db.Customers.AsNoTracking()
            .Where(c => !c.Anonymised && (c.Phone.StartsWith(search) || c.Phone == complete))
            .OrderBy(c => c.Phone).Select(c => new { c.Name, c.Phone }).Take(8).ToListAsync(Ct);
        return new
        {
            complete = complete != null,
            matches = matches.Select(c => new { c.Name, phone = local && c.Phone.StartsWith(country, StringComparison.Ordinal)
                ? trunk + c.Phone[country.Length..] : c.Phone })
        };
    }

    public record Enrollment(string BillCode, Guid Ticket, PublicSignupRequest Member, bool Consent);

    public async Task<object> Enroll(Guid id, Enrollment input, string? ip)
    {
        await RequireCashier();
        var seat = await MatchBill(input.BillCode, id);
        if (!input.Consent) throw new DomainException("Ask the customer for permission to join rewards.");
        if (!await Tickets(id).AnyAsync(t => t.Id == input.Ticket && t.PaidUtc == null && t.CustomerId == null, Ct))
            throw new ConflictException("Choose an unlinked ticket on the current bill.");
        var table = await Table(seat.TableId);
        await signup.SignupAtCounterAsync(table.QrToken, input.Member with { MarketingSmsOptIn = false }, ip, Ct);
        return new { registered = true };
    }

    public record MemberVisit(int[] Tickets, int Visit, int ItemPercent, int BillPercent, decimal Discount);
    record Priced(Receipt Receipt, CustomerReward? Reward, string Version, Dictionary<Guid, decimal> Discounts,
        Dictionary<int, string> Guests);
    public record Tender(Selection Selection, Guid ShiftId, string Version, decimal Cash, decimal Card);
    public record Refund(string Reason, Guid ShiftId);
    public record ReceiptLine(int Number, string Name, decimal UnitPrice, int Quantity);
    public record Receipt(string Restaurant, string Table, string Currency, ReceiptLine[] Lines,
        string? Offer, decimal ServicePercent, decimal TaxPercent, Charges Amounts, MemberVisit[]? Visits = null);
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

    async Task<Priced> Price(List<Order> orders, Selection input, List<Guid>? missing = null)
    {
        if (orders.Count == 0 || orders.Any(o => o.PaidUtc != null)) throw new ConflictException("Check outstanding tickets.");
        var r = await messages.RestaurantAsync(Ct);
        if (orders.Any(x => x.Currency != r.Currency)) throw new DomainException("Mixed currencies cannot be combined.");
        foreach (var (ticketId, raw) in input.Phones ?? [])
        {
            var ticket = orders.SingleOrDefault(o => o.Id == ticketId);
            if (ticket == null || ticket.CustomerId != null)
                throw new ConflictException("This ticket has changed. Check the customer and review again.");
            var phone = phones.NormalizeToE164(raw, r.DefaultCountryCode);
            var member = await db.Customers.SingleOrDefaultAsync(c => c.Phone == phone && !c.Anonymised, Ct);
            if (member == null)
            {
                if (missing == null) throw new DomainException("Confirm the member before taking payment.");
                missing.Add(ticketId);
                continue;
            }
            ticket.Attach(member.Id);
            ticket.LinkedBy = Actor;
        }
        var discounts = orders.ToDictionary(o => o.Id, _ => 0m);
        var visits = new List<MemberVisit>();
        var guests = new Dictionary<int, string>();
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
            if (discount <= 0 && rule.FreeItem.HasValue)
            {
                var dish = await db.MenuItems.Where(i => i.Id == rule.FreeItem).Select(i => i.Name).FirstOrDefaultAsync(Ct);
                throw new DomainException($"This reward requires {dish ?? "the eligible dish"} on ticket #{ticket.OrderNumber}. The code has not been used.");
            }
            if (discount <= 0) throw new DomainException("This offer has no eligible discount on that ticket.");
        }
        if (reward != null) discounts[input.Ticket!.Value] = discount;
        foreach (var group in orders.Where(o => o.CustomerId.HasValue).GroupBy(o => o.CustomerId!.Value))
        {
            var name = await db.Customers.Where(c => c.Id == group.Key && !c.Anonymised).Select(c => c.Name).SingleAsync(Ct);
            foreach (var ticket in group) guests[ticket.OrderNumber] = name;
            var visit = 1 + await db.Orders.Where(o => o.CustomerId == group.Key && o.PaidUtc != null && o.RefundedUtc == null)
                .Select(o => o.SeatingId ?? o.Id).Distinct().CountAsync(Ct);
            var tier = reward?.CustomerId == group.Key ? default : VisitDiscount.ForVisit(visit);
            // Cumulative rounding keeps the sum of ticket discounts equal to the member's bill discount.
            decimal basis = 0, saved = 0;
            foreach (var ticket in group.OrderBy(o => o.Id))
            {
                var items = ticket.Items.Sum(i => tier.PerUnit(i.UnitPrice) * i.Quantity);
                var prior = tier.OnBill(basis);
                basis += ticket.Total - items;
                var ticketDiscount = items + tier.OnBill(basis) - prior;
                discounts[ticket.Id] += ticketDiscount;
                saved += ticketDiscount;
            }
            visits.Add(new(group.Select(o => o.OrderNumber).ToArray(), visit, tier.ItemPercent, tier.BillPercent, saved));
            discount += saved;
        }
        var offer = reward?.Title;
        if (visits.Any(v => v.Discount > 0))
            offer = offer == null ? "Visit discount" : offer + " + visit discounts";
        var amounts = Charges.Calculate(orders.Sum(o => o.Total), discount, r.ServicePercent, r.TaxPercent);
        var receipt = new Receipt(r.Name, orders[0].TableLabel, r.Currency,
            orders.SelectMany(o => o.Items.OrderBy(i => i.Id).Select(i =>
                new ReceiptLine(o.OrderNumber, i.Name, i.UnitPrice, i.Quantity))).ToArray(),
            offer, r.ServicePercent, r.TaxPercent, amounts, visits.ToArray());
        var version = JsonSerializer.Serialize(new { receipt, input.Ticket, reward = reward?.Id,
            tickets = orders.Select(o => new { o.Id, o.CustomerId, o.Status }) });
        return new Priced(receipt, reward, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(version))), discounts, guests);
    }

    public async Task<object> Quote(Guid id, Selection input)
    {
        await RequireCashier();
        await MatchBill(input.BillCode, id);
        var missing = new List<Guid>();
        var quote = await Price(await Tickets(id).ToListAsync(Ct), input, missing);
        return new { quote.Receipt, version = missing.Count == 0 ? quote.Version : null, quote.Guests, missing };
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
        var seat = await MatchBill(input.Selection.BillCode, id);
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
            var basis = order.Total - quote.Discounts[order.Id];
            await loyalty.Credit(order, basis);
            if (order.Status == OrderStatus.Served) order.Change(OrderStatus.Completed, Actor);
            // Make a newly created account visible to the next round in this transaction.
            await db.SaveChangesAsync(Ct);
        }
        seat.BillCode = null;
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
