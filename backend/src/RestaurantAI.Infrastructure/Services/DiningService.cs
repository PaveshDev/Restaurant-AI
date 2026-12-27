using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Features.Menu;
using RestaurantAI.Application.Features.Orders;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Messaging.Brevo;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Services;

public sealed partial class DiningService(ApplicationDbContext db, NotificationService messages,
    RequestIdentity identity, ITenantContext scope, IQrTenantResolver resolver, IMenuService menu,
    IOrderRepository repo, IOrderNotifier notifier, LoyaltyService loyalty, IPhoneNumberNormalizer phones,
    RestaurantAI.Application.Features.Customers.IPublicScanService signup)
{
    Guid Actor => identity.Actor;
    CancellationToken Ct => identity.Cancellation;
    IQueryable<User> Waiters => Team.Where(x => x.Role != UserRole.Kitchen && x.Role != UserRole.Cashier && !x.CashierAccess);
    IQueryable<User> Team => db.Users.Where(u => u.TenantId == scope.TenantId && u.IsActive);
    Task<bool> CanCash() => Team.AnyAsync(x => x.Id == Actor && (x.Role == UserRole.Cashier || (x.Role == UserRole.RestaurantStaff && x.CashierAccess) ||
        x.Role == UserRole.RestaurantOwner || x.Role == UserRole.RestaurantManager), Ct);
    async Task RequireCashier()
    {
        if (!await CanCash()) throw new TenantAccessException("Cashier access required.");
    }
    IQueryable<Seating> Open => db.Set<Seating>().Where(s => s.ClosedUtc == null);
    async Task<Seating> Seat(Guid id) => await Open.SingleOrDefaultAsync(x => x.Id == id, Ct)
        ?? throw new ConflictException("Table visit is no longer open.");
    IQueryable<Order> Tickets(Guid id) => db.Orders.Include(x => x.Items)
        .Where(x => x.SeatingId == id && x.Status != OrderStatus.Cancelled).OrderBy(x => x.CreatedAtUtc);
    async Task<RestaurantTable> Table(Guid id) => await db.RestaurantTables.SingleOrDefaultAsync(t => t.Id == id && t.IsActive, Ct)
        ?? throw new NotFoundException("Table unavailable.");
    async Task<PublicMenuDto> Menu(RestaurantTable table)
    {
        var qr = await resolver.ResolveByTokenAsync(table.QrToken, Ct);
        if (qr == null || qr.TenantId != scope.TenantId) throw new DomainException("Table unavailable.");
        return await menu.GetPublicMenuAsync(qr, Ct);
    }
    public async Task<object> Dishes(Guid table)
    {
        var items = (await Menu(await Table(table))).Categories.SelectMany(c => c.Items).ToList();
        return items.Select(x => new { x.Id, x.Name, x.Price, x.Currency, x.ImageUrl,
            code = UniquePrefix(x.Id, items.Select(i => i.Id)) });
    }
    static string UniquePrefix(Guid id, IEnumerable<Guid> ids)
    {
        var hex = id.ToString("N").ToUpperInvariant();
        var length = 5;
        while (ids.Any(x => x != id && x.ToString("N").StartsWith(hex[..length], StringComparison.OrdinalIgnoreCase))) length++;
        return hex[..length];
    }

    public async Task<object> Board()
    {
        var r = await messages.RestaurantAsync(Ct);
        var seats = await Open.AsNoTracking().ToListAsync(Ct);
        var ids = seats.Select(x => x.Id).ToArray();
        var orders = await db.Orders.AsNoTracking().Include(x => x.Items).Include(x => x.History).AsSplitQuery()
            .Where(x => x.SeatingId != null && ids.Contains(x.SeatingId.Value) && x.Status != OrderStatus.Cancelled)
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(Ct);
        var guests = orders.Select(x => x.CustomerId).ToArray();
        var names = await db.Customers.Where(x => guests.Contains(x.Id) && !x.Anonymised).ToDictionaryAsync(x => x.Id, x => x.Name, Ct);
        var tables = await db.RestaurantTables.Where(t => t.IsActive || Open.Any(v => v.TableId == t.Id))
            .OrderBy(t => t.Label).Select(t => new { t.Id, t.Label, t.ServiceArea, branch = t.Branch!.Name }).ToListAsync(Ct);
        return new { actor = Actor, area = db.WaiterArea, canCash = await CanCash(), r.Currency, r.Name, r.ServicePercent, r.TaxPercent, tables,
            team = await Waiters.Where(u => db.WaiterArea == null || u.ServiceArea == db.WaiterArea || u.ServiceArea == null)
                .Select(u => new { u.Id, u.ServiceArea, name = u.FirstName == "Team" && u.LastName == "Member" ? u.Email : u.FirstName + " " + u.LastName }).ToListAsync(Ct),
            seats = seats.Select(s => new { s.Id, s.TableId, s.WaiterId, s.RequestedUtc, s.CreatedAtUtc,
                tickets = orders.Where(o => o.SeatingId == s.Id).Select(o => new {
                    o.Id, o.OrderNumber, o.Status, o.Total, o.Instructions, o.EnteredBy, o.AcknowledgedUtc, o.CollectedBy,
                    linked = o.CustomerId != null, guest = names.GetValueOrDefault(o.CustomerId ?? Guid.Empty),
                    escalated = o.Status == OrderStatus.Ready && o.AcknowledgedUtc == null &&
                        o.History.Any(h => h.To == OrderStatus.Ready && h.CreatedAtUtc <= messages.Now.AddMinutes(-2)),
                    items = o.Items.Select(i => new { i.Name, i.Quantity, i.Notes, i.UnitPrice })
                }) })
        };
    }

    public record Assignment(Guid TableId, Guid? SeatId, Guid WaiterId);
    public Task<Guid> Assign(Assignment input, bool manager) => messages.Locked(async () =>
    {
        var table = await Table(input.TableId);
        if (!await Waiters.AnyAsync(x => x.Id == input.WaiterId && (x.ServiceArea == null || x.ServiceArea == table.ServiceArea), Ct))
            throw new DomainException("Choose an active waiter assigned to this area.");
        var seat = await Open.SingleOrDefaultAsync(x => x.TableId == table.Id, Ct);
        if (seat?.Id != input.SeatId) throw new ConflictException("Table changed. Refresh and check the visit.");
        if (!manager && (seat?.WaiterId != null && seat.WaiterId != Actor || input.WaiterId != Actor))
            throw new DomainException("Ask a manager to reassign this table.");
        if (seat == null) db.Add(seat = new Seating(table, input.WaiterId));
        else
        {
            seat.WaiterId = input.WaiterId;
            foreach (var order in await Tickets(seat.Id).Where(x => x.Status == OrderStatus.Ready && x.CollectedBy == null).ToListAsync(Ct))
                order.AcknowledgedUtc = null;
        }
        return seat.Id;
    }, Ct);

    void Own(Seating seat, bool manager)
    {
        if (!manager && seat.WaiterId != Actor) throw new DomainException("Take this table first or ask its waiter.");
    }
    public record Ticket(Guid RequestId, List<LineRequest> Items, string? Instructions);
    public async Task<object> Place(Guid seatId, Ticket input, bool manager)
    {
        var created = false;
        var order = await messages.Locked(async () =>
        {
            var seat = await Seat(seatId);
            Own(seat, manager);
            if (input.RequestId == Guid.Empty || seat.WaiterId == null) throw new DomainException("Assign a waiter first.");
            var prior = await repo.Previous(seat.TableId, input.RequestId, Ct);
            if (prior != null)
            {
                if (prior.SeatingId != seatId || prior.EnteredBy != Actor) throw new ConflictException("Order key already used.");
                return prior;
            }
            var table = await Table(seat.TableId);
            var available = await Menu(table);
            var result = new Order(table.TenantId, table.RestaurantId, table.RestaurantBranchId, table.Id,
                table.Label, null, await repo.NextNumber(table.Id, Ct), available.Currency, input.Instructions, input.RequestId)
                { EnteredBy = Actor };
            OrderService.AddItems(result, input.Items, available.Categories.SelectMany(x => x.Items));
            await repo.Add(result, Ct);
            created = true;
            return result;
        }, Ct);
        if (created) await notifier.Publish(order, true);
        return new { order.Id, order.OrderNumber };
    }

    public Task<bool> TableAction(Guid id, string action, bool manager) => messages.Locked(async () =>
    {
        var seat = await Seat(id);
        Own(seat, manager);
        if (action == "release")
        {
            if (await Tickets(id).AnyAsync(Ct)) throw new DomainException("Settle all tickets first.");
            seat.ClosedUtc = messages.Now;
        }
        else if (action == "reopen")
        {
            seat.RequestedUtc = null;
            seat.BillCode = null;
        }
        else
        {
            if (!await Tickets(id).AnyAsync(Ct)) throw new DomainException("No orders to bill.");
            seat.RequestedUtc ??= messages.Now;
        }
        return true;
    }, Ct);

    public async Task<bool> GuestBill(string token)
    {
        var id = await repo.Resolve(token, Ct);
        return await messages.Locked(async () =>
        {
            var order = await db.Orders.SingleAsync(x => x.Id == id, Ct);
            if (order.SeatingId == null || order.PaidUtc != null || order.Status is not (OrderStatus.Served or OrderStatus.Completed))
                throw new DomainException("Ask your waiter for the bill.");
            var seat = await Seat(order.SeatingId.Value);
            seat.RequestedUtc ??= messages.Now;
            return true;
        }, Ct);
    }

    public Task<bool> Pickup(Guid orderId, bool collect, bool manager) => messages.Locked(async () =>
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, Ct);
        if (order?.SeatingId == null || order.Status != OrderStatus.Ready) throw new ConflictException("Check the ticket status.");
        Own(await Seat(order.SeatingId.Value), manager);
        order.AcknowledgedUtc ??= messages.Now;
        if (collect) order.CollectedBy ??= Actor;
        return true;
    }, Ct);

    public async Task<object> Renew(string token, Guid visitId)
    {
        var table = await resolver.ResolveByTokenAsync(token, Ct) ?? throw new NotFoundException("Table unavailable.");
        scope.SetTenant(table.TenantId, table.RestaurantId);
        return await messages.Locked<object>(async () =>
        {
            var since = messages.Now.AddHours(-4);
            var visit = await db.CustomerVisits.SingleOrDefaultAsync(v => v.Id == visitId &&
                v.RestaurantTableId == table.TableId && v.VisitedAtUtc >= since &&
                !db.Set<Seating>().Any(s => s.TableId == table.TableId && s.ClosedUtc >= v.VisitedAtUtc), Ct);
            if (visit == null || !await db.Customers.AnyAsync(x => x.Id == visit.CustomerId && !x.Anonymised, Ct))
                throw new DomainException("This visit has ended. Register at your current table.");
            visit.Renew(messages.Now);
            return new { visit.PairCode };
        }, Ct);
    }

    public record Pair(string Code, Guid? Confirmation);
    public Task<object> Link(Guid orderId, Pair input, bool manager) => messages.Locked<object>(async () =>
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, Ct);
        if (order?.SeatingId == null || order.CustomerId != null || order.Status == OrderStatus.Cancelled || order.PaidUtc != null)
            throw new ConflictException("Choose an unlinked, unpaid ticket.");
        var seat = await Seat(order.SeatingId.Value);
        if (!await CanCash()) Own(seat, manager);
        var code = input.Code.Trim().ToUpperInvariant();
        var since = messages.Now.AddMinutes(-30);
        var matches = await db.CustomerVisits.Where(v => v.PairCode == code && v.PairedOrder == null &&
            v.RestaurantTableId == order.TableId && (v.CodeRenewedUtc ?? v.VisitedAtUtc) >= since &&
            !db.Set<Seating>().Any(s => s.TableId == order.TableId && s.ClosedUtc >= v.VisitedAtUtc))
            .Take(2).ToListAsync(Ct);
        if (code.Length != 8 || matches.Count != 1) throw new DomainException("Check the table and code. Codes expire after 30 minutes and work once.");
        var visit = matches.Single();
        var guest = await db.Customers.SingleOrDefaultAsync(x => x.Id == visit.CustomerId && !x.Anonymised, Ct)
            ?? throw new DomainException("Guest unavailable.");
        if (input.Confirmation.HasValue)
        {
            if (input.Confirmation != guest.Id) throw new ConflictException("Check the guest again.");
            order.Attach(guest.Id);
            order.LinkedBy = Actor;
            visit.PairedOrder = order.Id;
        }
        return new { guest.Name, confirmation = guest.Id, order.OrderNumber, order.Total };
    }, Ct);
}
