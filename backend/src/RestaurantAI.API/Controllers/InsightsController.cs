using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Infrastructure.Services;
using static RestaurantAI.Infrastructure.Services.InsightsService;

namespace RestaurantAI.API.Controllers;

[ApiController, Route("api/insights"), Authorize(Roles = "RestaurantOwner,RestaurantManager")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InsightsController(InsightsService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Report(DateOnly from, DateOnly to, bool csv = false)
    {
        var result = await service.Report(from, to, HttpContext.RequestAborted);
        if (!csv) return Ok(result);
        var lines = result.Data.Select(x => FormattableString.Invariant($"{x.Key},{x.Value}"));
        return File(System.Text.Encoding.UTF8.GetBytes("Metric,Value\r\n" + string.Join("\r\n",lines)), "text/csv", "restaurant-report.csv");
    }

    [Authorize(Roles = "RestaurantOwner"), HttpGet("customers/{id:guid}")]
    public async Task<IActionResult> Export(Guid id)
    => File(await service.Export(id), "application/json", "customer.json");

    [Authorize(Roles = "RestaurantOwner"), HttpDelete("customers/{id:guid}")]
    public Task<bool> Erase(Guid id, CancellationToken ct)
    => service.Erase(id, ct);
}
