using RestaurantAI.Application.Features.Menu;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Orders;

public record LineRequest(Guid MenuItemId, int Quantity, string? Notes);
public record PlaceRequest(List<LineRequest> Items, string? Instructions);
public record StatusRequest(OrderStatus Status, string? Reason);
public record FeedbackRequest(int Rating, string? Comment);
public record OrderTable(Guid Id, string Label);
public record OrderReceipt(int OrderNumber, string TrackingToken);
public record OrderLine(Guid MenuItemId, string Name, decimal UnitPrice, int Quantity, string? Notes);
public record Progress(OrderStatus Status, DateTime AtUtc);
public record FeedbackView(Guid OrderId, int OrderNumber, string TableLabel, int Rating, string? Comment, DateTime CreatedAtUtc);
public record ReviewLink(string? Url);
public record OrderView(Guid Id, int OrderNumber, string TableLabel, OrderStatus Status, string? Instructions,
    decimal Subtotal, decimal Total, string Currency, string PaymentStatus, DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc, List<OrderLine> Items, List<Progress> History, int? Rating, bool AllergyNote, bool HasSeating, bool Refunded)
{
    public static OrderView From(Order order) => new(order.Id, order.OrderNumber, order.TableLabel, order.Status,
        order.Instructions, order.Subtotal, order.Total, order.Currency, order.PaymentStatus.ToString(),
        order.CreatedAtUtc, order.UpdatedAtUtc,
        order.Items.Select(i => new OrderLine(i.MenuItemId, i.Name, i.UnitPrice, i.Quantity, i.Notes)).ToList(),
        order.History.OrderBy(h => h.CreatedAtUtc).Select(h => new Progress(h.To, h.CreatedAtUtc)).ToList(),
        order.Feedback?.Rating, order.Instructions != null || order.Items.Any(i => i.Notes != null), order.SeatingId.HasValue, order.RefundedUtc.HasValue);
}

public interface IOrderNotifier
{
    Task Publish(Order order, bool placed);
}

public interface IOrderRepository
{
    Task<T> Write<T>(Guid tenant, Func<Task<T>> action, CancellationToken ct);
    Task<Order?> Find(Guid id, CancellationToken ct);
    Task<Guid> Resolve(string token, CancellationToken ct);
    Task<Order?> Previous(Guid table, Guid request, CancellationToken ct);
    Task<Guid?> Customer(Guid table, Guid? visit, CancellationToken ct);
    Task<int> NextNumber(Guid table, CancellationToken ct);
    Task Add(Order order, CancellationToken ct);
    Task<List<OrderView>> List(bool active, OrderStatus? status, DateOnly? date, Guid? table, int page, CancellationToken ct, bool kitchenOnly = false);
    Task<List<OrderTable>> Tables(CancellationToken ct);
    Task<List<FeedbackView>> Feedback(int? rating, int page, CancellationToken ct);
    Task<string?> Url(Guid restaurant, CancellationToken ct);
}

public sealed class OrderService(IOrderRepository repo, IQrTenantResolver qr, ITenantContext tenant,
    IMenuService menu, IOrderNotifier notifier, INotificationScheduler scheduler)
{
    public async Task<OrderReceipt> Place(string token, PlaceRequest request, Guid? visit, Guid? key, CancellationToken ct)
    {
        var table = await qr.ResolveByTokenAsync(token, ct) ?? throw new NotFoundException("Table not found.");
        tenant.SetTenant(table.TenantId, table.RestaurantId);
        var requestId = key ?? Guid.NewGuid();
        if (requestId == Guid.Empty) throw new DomainException("Invalid order key.");
        var created = false;
        var order = await repo.Write(table.TenantId, async () =>
        {
            var prior = await repo.Previous(table.TableId, requestId, ct);
            if (prior != null) return prior;
            var number = await repo.NextNumber(table.TableId, ct);
            var customer = await repo.Customer(table.TableId, visit, ct);
            var available = await menu.GetPublicMenuAsync(table, ct);
            var result = new Order(table.TenantId, table.RestaurantId, table.BranchId, table.TableId,
                table.TableLabel, customer, number, table.Currency, request.Instructions, requestId);
            AddItems(result, request.Items, available.Categories.SelectMany(c => c.Items));
            await repo.Add(result, ct);
            created = true;
            return result;
        }, ct);
        if (created) await notifier.Publish(order, true);
        return new(order.OrderNumber, order.TrackingToken);
    }

    public static void AddItems(Order order, List<LineRequest> lines, IEnumerable<PublicMenuItemDto> menu)
    {
        if (lines is not { Count: > 0 and <= 30 }) throw new DomainException("Select 1 to 30 items.");
        var available = menu.ToDictionary(i => i.Id);
        foreach (var line in lines)
        {
            if (line == null || !available.TryGetValue(line.MenuItemId, out var item))
                throw new DomainException("An item is unavailable. Please check the menu.");
            order.Add(item.Id, item.Name, item.Currency, item.Price, line.Quantity, line.Notes);
        }
    }

    public async Task<OrderView> Get(string token, CancellationToken ct) =>
        OrderView.From(await Require(await repo.Resolve(token, ct), ct));

    public async Task<Order> Require(Guid id, CancellationToken ct) =>
        await repo.Find(id, ct) ?? throw new NotFoundException("Order not found.");

    public async Task<OrderView> Cancel(string token, CancellationToken ct) =>
        await Change(await repo.Resolve(token, ct), new(OrderStatus.Cancelled, null), null, ct);

    public async Task<OrderView> Change(Guid id, StatusRequest change, Guid? staff, CancellationToken ct)
    {
        var order = await repo.Write(tenant.TenantId!.Value, async () =>
        {
            var current = await Require(id, ct);
            current.Change(change.Status, staff, change.Reason);
            return current;
        }, ct);
        if (order.Status is OrderStatus.Served or OrderStatus.Completed)
            await scheduler.ScheduleReviewAsync(order.TenantId, order.Id, ct);
        await notifier.Publish(order, false);
        return OrderView.From(order);
    }
}

public sealed class KitchenOrderService(OrderService orders, IOrderRepository repo)
{
    public Task<List<OrderTable>> Tables(CancellationToken ct) => repo.Tables(ct);
    public Task<List<OrderView>> List(bool active, OrderStatus? status, DateOnly? date, Guid? table, int page, CancellationToken ct, bool kitchenOnly = false)
        => repo.List(active, status, date, table, page, ct, kitchenOnly);
    public async Task<OrderView> Get(Guid id, CancellationToken ct) => OrderView.From(await orders.Require(id, ct));
    public Task<OrderView> Change(Guid id, StatusRequest request, Guid staff, CancellationToken ct)
        => orders.Change(id, request, staff, ct);
}

public sealed class FeedbackService(OrderService orders, IOrderRepository repo, ITenantContext tenant)
{
    public Task<List<FeedbackView>> List(int? rating, int page, CancellationToken ct) => repo.Feedback(rating, page, ct);

    public async Task<OrderView> Submit(string token, FeedbackRequest input, CancellationToken ct)
    {
        var id = await repo.Resolve(token, ct);
        return await repo.Write(tenant.TenantId!.Value, async () =>
        {
            var order = await orders.Require(id, ct);
            order.Rate(input.Rating, input.Comment);
            return OrderView.From(order);
        }, ct);
    }

    public async Task<ReviewLink> Invite(string token, bool click, CancellationToken ct)
    {
        var id = await repo.Resolve(token, ct);
        return await repo.Write(tenant.TenantId!.Value, async () =>
        {
            var order = await orders.Require(id, ct);
            var url = Restaurant.ReviewLink(await repo.Url(order.RestaurantId, ct));
            if (url != null) order.Invite(click);
            else if (order.Status is not (OrderStatus.Served or OrderStatus.Completed))
                throw new DomainException("Review invitations open after service.");
            return new ReviewLink(url);
        }, ct);
    }
}
