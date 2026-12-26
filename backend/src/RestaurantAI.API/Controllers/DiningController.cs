using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantAI.Infrastructure.Services;
using static RestaurantAI.Infrastructure.Services.DiningService;

namespace RestaurantAI.API.Controllers;

[ApiController, Route("api/dining"), Authorize(Roles = "RestaurantOwner,RestaurantManager,RestaurantStaff,Cashier")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DiningController(DiningService service) : ControllerBase
{
    const string Managers = "RestaurantOwner,RestaurantManager";
    const string FloorTeam = Managers + ",RestaurantStaff";
    bool Manager => User.IsInRole("RestaurantOwner") || User.IsInRole("RestaurantManager");

    [HttpGet] public Task<object> Board() => service.Board();
    [Authorize(Roles = FloorTeam)]
    [HttpGet("menu/{table:guid}")] public Task<object> Items(Guid table) => service.Dishes(table);
    [Authorize(Roles = FloorTeam)]
    [HttpPost("assign")] public Task<Guid> Assign(Assignment input) => service.Assign(input, Manager);
    [Authorize(Roles = FloorTeam)]
    [HttpPost("{id:guid}/tickets")] public Task<object> Place(Guid id, Ticket input) => service.Place(id, input, Manager);
    [Authorize(Roles = FloorTeam)]
    [HttpPost("{id:guid}/{operation:regex(^(request|reopen|release)$)}")]
    public Task<bool> Table(Guid id, string operation) => service.TableAction(id, operation, Manager);
    [HttpPost("ticket/{id:guid}/pair"), EnableRateLimiting("loyalty")]
    public Task<object> PairGuest(Guid id, Pair input) => service.Link(id, input, Manager);
    [Authorize(Roles = FloorTeam)]
    [HttpPost("ticket/{id:guid}/acknowledge")] public Task<bool> Ack(Guid id) => service.Pickup(id, false, Manager);
    [Authorize(Roles = FloorTeam)]
    [HttpPost("ticket/{id:guid}/collect")] public Task<bool> Collect(Guid id) => service.Pickup(id, true, Manager);
    [AllowAnonymous, HttpPost("~/api/public/scan/{qrToken}/visit-code"), EnableRateLimiting("loyalty")]
    public Task<object> RefreshCode(string qrToken)
    {
        if (!Guid.TryParse(Request.Headers["X-Visit-Session"], out var session) ||
            !Guid.TryParse(Request.Cookies["visit-" + session], out var visit))
            throw new RestaurantAI.Domain.Exceptions.DomainException("Register at this table first.");
        return service.Renew(qrToken, visit);
    }

    [AllowAnonymous, HttpPost("~/api/public/orders/{trackingToken}/bill")]
    public Task<bool> RequestBill(string trackingToken) => service.GuestBill(trackingToken);
    [HttpGet("register")] public Task<object> Register() => service.Register();
    [Authorize(Roles = FloorTeam)]
    [HttpPost("{id:guid}/bill-code")] public Task<object> ShowCode(Guid id) => service.ShowBillCode(id, Manager);
    [HttpPost("find-bill"), EnableRateLimiting("checkout")]
    public Task<object> Find(BillLookup input) => service.FindBill(input);
    [HttpPost("{id:guid}/member-search"), EnableRateLimiting("member-search")]
    public Task<object> Search(Guid id, MemberSearch input) => service.SearchMembers(id, input);
    [HttpPost("{id:guid}/enroll"), EnableRateLimiting("loyalty")]
    public Task<object> Enroll(Guid id, Enrollment input) => service.Enroll(id, input, HttpContext.Connection.RemoteIpAddress?.ToString());
    [HttpPost("{id:guid}/quote"), EnableRateLimiting("checkout")]
    public Task<object> Preview(Guid id, Selection input) => service.Quote(id, input);
    [HttpPost("{id:guid}/settle"), EnableRateLimiting("checkout")]
    public Task<Guid> Pay(Guid id, Tender input) => service.Settle(id, input);
    [HttpPost("drawer")] public Task<Guid> Shift(Drawer input) => service.DrawerChange(input);
    [HttpPost("rates"), Authorize(Roles = Managers)] public Task<bool> Update(Rates input) => service.Configure(input);
    [HttpPost("benefits"), Authorize(Roles = Managers)] public Task<bool> Offer(Rule input) => service.Map(input);
    [HttpPost("refund/{id:guid}"), Authorize(Roles = Managers)] public Task<bool> Return(Guid id, Refund input) => service.ReturnBill(id, input);
}
