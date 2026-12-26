using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAI.Application.DTOs.Restaurants;
using RestaurantAI.Application.Features.Restaurants;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class RestaurantsController : ControllerBase
{
    private readonly IRestaurantService _restaurantService;

    public RestaurantsController(IRestaurantService restaurantService)
    {
        _restaurantService = restaurantService;
    }

    [HttpGet("current")]
    [Authorize(Roles = $"{nameof(UserRole.RestaurantOwner)},{nameof(UserRole.RestaurantManager)},{nameof(UserRole.RestaurantStaff)},{nameof(UserRole.Kitchen)},{nameof(UserRole.Cashier)}")]
    public async Task<ActionResult<RestaurantSummaryDto>> GetCurrent(CancellationToken cancellationToken)
    {
        var result = await _restaurantService.GetCurrentAsync(cancellationToken);
        return Ok(result);
    }

    [HttpPut("current/profile")]
    [Authorize(Roles = nameof(UserRole.RestaurantOwner))]
    public async Task<ActionResult<RestaurantSummaryDto>> UpdateProfile(
        [FromBody] UpdateRestaurantProfileRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _restaurantService.UpdateProfileAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPut("current/automation-defaults")]
    [Authorize(Roles = $"{nameof(UserRole.RestaurantOwner)},{nameof(UserRole.RestaurantManager)}")]
    public async Task<ActionResult<RestaurantSummaryDto>> UpdateAutomationDefaults(
        [FromBody] UpdateAutomationDefaultsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _restaurantService.UpdateAutomationDefaultsAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("current/branches")]
    [Authorize(Roles = nameof(UserRole.RestaurantOwner))]
    public async Task<ActionResult<BranchDto>> AddBranch(
        [FromBody] CreateBranchRequest request,
        CancellationToken cancellationToken)
    {
        var branch = await _restaurantService.AddBranchAsync(request, cancellationToken);
        return Created(string.Empty, branch);
    }
}
