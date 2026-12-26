using Microsoft.AspNetCore.Mvc;

namespace RestaurantAI.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "healthy", service = "RestaurantAI.API",
        revision = Environment.GetEnvironmentVariable("RENDER_GIT_COMMIT") });

    [HttpGet("ready")]
    public async Task<IActionResult> Ready([FromServices] Infrastructure.Services.DatabaseReadiness database, CancellationToken ct)
    {
        return await database.Check(ct) ? Ok(new { status = "ready" }) : StatusCode(503);
    }
}
