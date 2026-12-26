using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Infrastructure.Services;
using static RestaurantAI.Infrastructure.Services.PlatformService;

namespace RestaurantAI.API.Controllers;

[ApiController, Route("api/platform"), Authorize(Roles = "SuperAdmin")]
public sealed class PlatformController(PlatformService service) : ControllerBase
{
    [HttpGet]
    public Task<object> Overview()
    => service.Overview();

    [HttpGet("{id:guid}")]
    public Task<object> Detail(Guid id)
    => service.Detail(id);

    [HttpPut("{id:guid}")]
    public Task<bool> Update(Guid id, Limits input)
    => service.Update(id, input);
}
