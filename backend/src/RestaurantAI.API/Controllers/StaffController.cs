using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Infrastructure.Services;
using static RestaurantAI.Infrastructure.Services.StaffService;

namespace RestaurantAI.API.Controllers;

[ApiController, Route("api/staff"), Authorize(Roles = "RestaurantOwner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StaffController(StaffService service) : ControllerBase
{
    [HttpGet]
    public Task<object> List()
    => service.List();

    [HttpPost]
    public Task<object> Invite(Member input, CancellationToken ct)
    => service.Invite(input, ct);

    [HttpPatch("{id:guid}")]
    public Task<bool> Update(Guid id, Member input, CancellationToken ct)
    => service.Update(id, input, ct);

    [AllowAnonymous, HttpPost("reset"), EnableRateLimiting("staff-send")]
    public async Task<IActionResult> Reset(Recovery input, CancellationToken ct)
    {
        await service.Reset(input, ct);
        return Accepted();
    }

    [AllowAnonymous, HttpPost("access"), EnableRateLimiting("loyalty")]
    public Task<bool> Accept(Password input)
    => service.Accept(input);
}
