using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAI.Application.Features.Orders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.API.Controllers;

[ApiController, AllowAnonymous, Route("api/public/orders/{trackingToken}")]
[Produces("application/json"), ProducesResponseType(400), ProducesResponseType(404), ProducesResponseType(429)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicOrdersController(OrderService orders, FeedbackService feedback) : ControllerBase
{
    [HttpPost("~/api/public/scan/{qrToken}/orders"), ProducesResponseType(typeof(OrderReceipt), 200)]
    public Task<OrderReceipt> Place(string qrToken, PlaceRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? key, CancellationToken ct)
    {
        Guid? visit = Guid.TryParse(Request.Headers["X-Visit-Session"], out var session) &&
            Guid.TryParse(Request.Cookies["visit-" + session], out var id) ? id : null;
        return orders.Place(qrToken, request, visit, key, ct);
    }

    [HttpGet, ProducesResponseType(typeof(OrderView), 200)]
    public Task<OrderView> Get(string trackingToken, CancellationToken ct) => orders.Get(trackingToken, ct);

    [HttpPost("cancel"), ProducesResponseType(typeof(OrderView), 200)]
    public Task<OrderView> Cancel(string trackingToken, CancellationToken ct) => orders.Cancel(trackingToken, ct);

    [HttpPost("feedback"), ProducesResponseType(typeof(OrderView), 200), ProducesResponseType(409)]
    public Task<OrderView> Submit(string trackingToken, FeedbackRequest request, CancellationToken ct)
        => feedback.Submit(trackingToken, request, ct);

    [HttpGet("review-invitation"), ProducesResponseType(typeof(ReviewLink), 200)]
    public Task<ReviewLink> Invitation(string trackingToken, CancellationToken ct) => feedback.Invite(trackingToken, false, ct);

    [HttpPost("review-invitation/click"), ProducesResponseType(typeof(ReviewLink), 200)]
    public Task<ReviewLink> Click(string trackingToken, CancellationToken ct) => feedback.Invite(trackingToken, true, ct);
}

[ApiController, Route("api/orders"), Authorize(Roles = "RestaurantOwner,RestaurantManager,RestaurantStaff,Kitchen,Cashier")]
[Produces("application/json"), ProducesResponseType(401), ProducesResponseType(403), ProducesResponseType(404)]
public sealed class OrdersController(KitchenOrderService orders, FeedbackService feedback) : ControllerBase
{
    private const string HistoryRoles = "RestaurantOwner,RestaurantManager,Cashier";

    [Authorize(Roles = HistoryRoles + ",Kitchen"), HttpGet, ProducesResponseType(typeof(List<OrderView>), 200)]
    public async Task<ActionResult<List<OrderView>>> List(CancellationToken ct, bool active = true, OrderStatus? status = null,
        DateOnly? date = null, Guid? table = null, int page = 1)
    {
        var kitchen = User.IsInRole("Kitchen");
        if (kitchen && !active) return Forbid();
        return await orders.List(active, status, date, table, page, ct, kitchen);
    }

    [Authorize(Roles = HistoryRoles), HttpGet("tables"), ProducesResponseType(typeof(List<OrderTable>), 200)]
    public Task<List<OrderTable>> Tables(CancellationToken ct) => orders.Tables(ct);

    [Authorize(Roles = HistoryRoles), HttpGet("{id:guid}"), ProducesResponseType(typeof(OrderView), 200)]
    public Task<OrderView> Get(Guid id, CancellationToken ct) => orders.Get(id, ct);

    [HttpPatch("{id:guid}/status"), ProducesResponseType(typeof(OrderView), 200), ProducesResponseType(400)]
    public async Task<ActionResult<OrderView>> Change(Guid id, StatusRequest request, CancellationToken ct)
    {
        var allowed = User.IsInRole("RestaurantOwner") || User.IsInRole("RestaurantManager") ||
            (User.IsInRole("Kitchen") && request.Status is OrderStatus.Accepted or OrderStatus.Preparing or OrderStatus.Ready) ||
            (User.IsInRole("RestaurantStaff") && request.Status == OrderStatus.Served);
        if (!allowed) return Forbid();
        return await orders.Change(id, request, Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), ct);
    }

    [Authorize(Roles = "RestaurantOwner,RestaurantManager"), HttpGet("~/api/feedback"), ProducesResponseType(typeof(List<FeedbackView>), 200)]
    public Task<List<FeedbackView>> Feedback(CancellationToken ct, int? rating = null, int page = 1)
        => feedback.List(rating, page, ct);
}
