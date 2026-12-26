using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Features.Orders;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Repositories;

public sealed class OrderRepository(ApplicationDbContext db, ITenantContext tenant) : IOrderRepository
{
    private IQueryable<Order> Orders => db.Orders.Include(o => o.Items).Include(o => o.History)
        .Include(o => o.Feedback).Include(o => o.Invitation).AsSplitQuery();

    public async Task<T> Write<T>(Guid tenantId, Func<Task<T>> action, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql())
        {
            var key = BitConverter.ToInt64(tenantId.ToByteArray());
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})", ct);
        }
        var result = await action();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    public Task<Order?> Find(Guid id, CancellationToken ct) => Orders.SingleOrDefaultAsync(o => o.Id == id, ct);

    public async Task<Guid> Resolve(string token, CancellationToken ct)
    {
        var row = await db.Orders.IgnoreQueryFilters().Where(o => o.TrackingToken == token &&
            db.Tenants.Any(t => t.Id == o.TenantId && (t.Status == Domain.Enums.TenantStatus.Active || t.Status == Domain.Enums.TenantStatus.Trial)))
            .Select(o => new { o.Id, o.TenantId, o.RestaurantId }).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("Order not found.");
        tenant.SetTenant(row.TenantId, row.RestaurantId);
        return row.Id;
    }

    public Task<Order?> Previous(Guid table, Guid request, CancellationToken ct) =>
        db.Orders.SingleOrDefaultAsync(o => o.TableId == table && o.RequestId == request, ct);

    public Task<Guid?> Customer(Guid table, Guid? visit, CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddHours(-4);
        var lastClose = db.Set<Seating>().Where(x => x.TableId == table && x.ClosedUtc != null);
        return db.CustomerVisits.Where(v => v.Id == visit && v.RestaurantTableId == table && v.VisitedAtUtc >= cutoff && !lastClose.Any(s => s.ClosedUtc >= v.VisitedAtUtc))
            .Select(v => (Guid?)v.CustomerId).SingleOrDefaultAsync(ct);
    }

    public async Task<int> NextNumber(Guid table, CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddMinutes(-10);
        if (await db.Orders.CountAsync(o => o.TableId == table && o.CreatedAtUtc >= since, ct) >= 10)
            throw new DomainException("Table order limit reached. Please ask your server.");
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        return (await db.Orders.Where(o => o.OrderDay == day).MaxAsync(o => (int?)o.OrderNumber, ct) ?? 0) + 1;
    }

    public async Task Add(Order order, CancellationToken ct)
    {
        var seat = await db.Set<Seating>().SingleOrDefaultAsync(x => x.TableId == order.TableId && x.ClosedUtc == null, ct);
        if (seat == null)
        {
            var table = await db.RestaurantTables.SingleAsync(x => x.Id == order.TableId, ct);
            seat = new Seating(table, null);
            db.Add(seat);
        }
        if (seat.RequestedUtc != null) throw new DomainException("A bill was requested. Ask your waiter to reopen ordering.");
        order.SeatingId = seat.Id;
        db.Orders.Add(order);
    }

    public async Task<List<OrderView>> List(bool active, OrderStatus? status, DateOnly? date, Guid? table, int page, CancellationToken ct, bool kitchenOnly = false)
    {
        var query = Orders.AsNoTracking();
        if (kitchenOnly) query = query.Where(o => o.Status != OrderStatus.Served);
        if (active || kitchenOnly) query = query.Where(o => o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Completed);
        if (status.HasValue) query = query.Where(o => o.Status == status);
        if (date.HasValue) query = query.Where(o => o.OrderDay == date);
        if (table.HasValue) query = query.Where(o => o.TableId == table);
        var rows = await query.OrderByDescending(o => o.CreatedAtUtc).ThenBy(o => o.Id)
            .Skip(Offset(page)).Take(50).ToListAsync(ct);
        return rows.Select(OrderView.From).ToList();
    }

    private static int Offset(int page) => page is >= 1 and <= 1000000
        ? (page - 1) * 50 : throw new DomainException("Invalid page.");

    public Task<List<OrderTable>> Tables(CancellationToken ct) =>
        db.RestaurantTables.OrderBy(t => t.Label).Select(t => new OrderTable(t.Id, t.Label)).ToListAsync(ct);

    public Task<List<FeedbackView>> Feedback(int? rating, int page, CancellationToken ct)
    {
        var query = db.Orders.Where(o => o.Feedback != null);
        if (rating.HasValue) query = query.Where(o => o.Feedback!.Rating == rating);
        return query.OrderByDescending(o => o.Feedback!.CreatedAtUtc).ThenBy(o => o.Id)
            .Skip(Offset(page)).Take(50)
            .Select(o => new FeedbackView(o.Id, o.OrderNumber, o.TableLabel, o.Feedback!.Rating,
                o.Feedback.Comment, o.Feedback.CreatedAtUtc)).ToListAsync(ct);
    }

    public Task<string?> Url(Guid restaurant, CancellationToken ct) =>
        db.Restaurants.Where(r => r.Id == restaurant).Select(r => r.GoogleReviewUrl).SingleAsync(ct);
}
