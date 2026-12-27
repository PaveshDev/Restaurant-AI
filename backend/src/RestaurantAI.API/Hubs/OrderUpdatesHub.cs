using Microsoft.AspNetCore.SignalR;
using RestaurantAI.Application.Features.Orders;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.API.Hubs;

public sealed class OrderUpdatesHub(IOrderRepository repo) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var user = Context.User;
        if (user?.Identity?.IsAuthenticated == true)
        {
            if (!Guid.TryParse(user.FindFirst("tenant_id")?.Value, out var tenant) ||
                !(user.IsInRole("RestaurantOwner") || user.IsInRole("RestaurantManager") || user.IsInRole("RestaurantStaff") ||
                  user.IsInRole("Cashier") || user.IsInRole("Kitchen")))
            {
                Context.Abort();
                return;
            }
            // Waiters refresh their scoped floor board instead of receiving tenant-wide ticket IDs.
            if (!user.IsInRole("RestaurantStaff"))
                await Groups.AddToGroupAsync(Context.ConnectionId, $"tenant-{tenant}");
        }
        await base.OnConnectedAsync();
    }

    public async Task Track(string token)
    {
        if (Context.User?.Identity?.IsAuthenticated == true || Context.Items.ContainsKey("order"))
            throw new HubException("Order unavailable.");
        try
        {
            var id = await repo.Resolve(token, Context.ConnectionAborted);
            Context.Items["order"] = id;
            await Groups.AddToGroupAsync(Context.ConnectionId, $"order-{id}");
        }
        catch (NotFoundException) { throw new HubException("Order unavailable."); }
    }
}

public sealed class OrderNotifier(IHubContext<OrderUpdatesHub> hub, ILogger<OrderNotifier> log) : IOrderNotifier
{
    public async Task Publish(Order order, bool placed)
    {
        log.LogInformation("Order {OrderId} in tenant {TenantId} is {Status}", order.Id, order.TenantId, order.Status);
        var data = new { order.Id, order.OrderNumber, order.Status };
        try
        {
            var kitchen = $"tenant-{order.TenantId}";
            if (placed) await hub.Clients.Group(kitchen).SendAsync("NewOrderPlaced", data);
            else
            {
                var audience = hub.Clients.Groups(kitchen, $"order-{order.Id}");
                await audience.SendAsync("OrderStatusChanged", data);
                if (order.Status == OrderStatus.Cancelled) await audience.SendAsync("OrderCancelled", data);
            }
        }
        catch (Exception ex)
        {
            log.LogWarning("Order update delivery failed for {OrderId} ({ErrorType})", order.Id, ex.GetType().Name);
        }
    }
}
