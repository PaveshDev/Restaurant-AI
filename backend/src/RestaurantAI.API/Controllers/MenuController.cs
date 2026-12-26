using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAI.Application.Features.Menu;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{nameof(UserRole.RestaurantOwner)},{nameof(UserRole.RestaurantManager)}")]
[Produces("application/json")]
public sealed class MenuController : ControllerBase
{
    private readonly IMenuService _menuService;

    public MenuController(IMenuService menuService)
    {
        _menuService = menuService;
    }

    [HttpGet("categories")]
    [ProducesResponseType(typeof(IReadOnlyList<MenuCategoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MenuCategoryDto>>> ListCategories(CancellationToken cancellationToken) =>
        Ok(await _menuService.ListCategoriesAsync(cancellationToken));

    [HttpPost("categories")]
    [ProducesResponseType(typeof(MenuCategoryDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MenuCategoryDto>> CreateCategory(
        [FromBody] CreateMenuCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _menuService.CreateCategoryAsync(request, cancellationToken);
        return CreatedAtAction(nameof(ListCategories), new { id = created.Id }, created);
    }

    [HttpPut("categories/{id:guid}")]
    [ProducesResponseType(typeof(MenuCategoryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuCategoryDto>> UpdateCategory(
        Guid id,
        [FromBody] UpdateMenuCategoryRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _menuService.UpdateCategoryAsync(id, request, cancellationToken));

    [HttpDelete("categories/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken cancellationToken)
    {
        await _menuService.DeleteCategoryAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("items")]
    [ProducesResponseType(typeof(IReadOnlyList<MenuItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MenuItemDto>>> ListItems(
        [FromQuery] Guid? categoryId,
        CancellationToken cancellationToken) =>
        Ok(await _menuService.ListItemsAsync(categoryId, cancellationToken));

    [HttpGet("items/{id:guid}")]
    [ProducesResponseType(typeof(MenuItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuItemDto>> GetItem(Guid id, CancellationToken cancellationToken) =>
        Ok(await _menuService.GetItemAsync(id, cancellationToken));

    [HttpPost("items")]
    [ProducesResponseType(typeof(MenuItemDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MenuItemDto>> CreateItem(
        [FromBody] CreateMenuItemRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _menuService.CreateItemAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetItem), new { id = created.Id }, created);
    }

    [HttpPut("items/{id:guid}")]
    [ProducesResponseType(typeof(MenuItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuItemDto>> UpdateItem(
        Guid id,
        [FromBody] UpdateMenuItemRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _menuService.UpdateItemAsync(id, request, cancellationToken));

    [HttpPatch("items/{id:guid}/availability")]
    [ProducesResponseType(typeof(MenuItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuItemDto>> ToggleItemAvailability(
        Guid id,
        [FromBody] ToggleMenuItemAvailabilityRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _menuService.ToggleItemAvailabilityAsync(id, request.IsAvailable, cancellationToken));

    [HttpPatch("items/{id:guid}/allergen-verification")]
    [ProducesResponseType(typeof(MenuItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuItemDto>> SetAllergenVerification(
        Guid id,
        [FromBody] SetAllergenVerificationRequest request,
        CancellationToken cancellationToken)
    {
        var userClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        Guid? userId = Guid.TryParse(userClaim, out var parsed) ? parsed : null;
        return Ok(await _menuService.SetAllergenVerificationAsync(id, request.Verified, userId, cancellationToken));
    }

    [HttpDelete("items/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteItem(Guid id, CancellationToken cancellationToken)
    {
        await _menuService.DeleteItemAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("items/{itemId:guid}/ingredients")]
    [ProducesResponseType(typeof(MenuIngredientDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MenuIngredientDto>> AddIngredient(
        Guid itemId,
        [FromBody] UpsertMenuIngredientRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _menuService.AddIngredientAsync(itemId, request, cancellationToken);
        return Created(string.Empty, created);
    }

    [HttpPut("items/{itemId:guid}/ingredients/{ingredientId:guid}")]
    [ProducesResponseType(typeof(MenuIngredientDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuIngredientDto>> UpdateIngredient(
        Guid itemId,
        Guid ingredientId,
        [FromBody] UpsertMenuIngredientRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _menuService.UpdateIngredientAsync(itemId, ingredientId, request, cancellationToken));

    [HttpDelete("items/{itemId:guid}/ingredients/{ingredientId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteIngredient(
        Guid itemId,
        Guid ingredientId,
        CancellationToken cancellationToken)
    {
        await _menuService.DeleteIngredientAsync(itemId, ingredientId, cancellationToken);
        return NoContent();
    }

    [HttpPost("items/{itemId:guid}/allergens")]
    [ProducesResponseType(typeof(MenuAllergenDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MenuAllergenDto>> AddAllergen(
        Guid itemId,
        [FromBody] UpsertMenuAllergenRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _menuService.AddAllergenAsync(itemId, request, cancellationToken);
        return Created(string.Empty, created);
    }

    [HttpPut("items/{itemId:guid}/allergens/{allergenId:guid}")]
    [ProducesResponseType(typeof(MenuAllergenDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuAllergenDto>> UpdateAllergen(
        Guid itemId,
        Guid allergenId,
        [FromBody] UpsertMenuAllergenRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _menuService.UpdateAllergenAsync(itemId, allergenId, request, cancellationToken));

    [HttpDelete("items/{itemId:guid}/allergens/{allergenId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAllergen(
        Guid itemId,
        Guid allergenId,
        CancellationToken cancellationToken)
    {
        await _menuService.DeleteAllergenAsync(itemId, allergenId, cancellationToken);
        return NoContent();
    }

    [HttpPost("items/{itemId:guid}/availabilities")]
    [ProducesResponseType(typeof(MenuAvailabilityDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MenuAvailabilityDto>> AddAvailability(
        Guid itemId,
        [FromBody] CreateMenuAvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _menuService.AddAvailabilityAsync(itemId, request, cancellationToken);
        return Created(string.Empty, created);
    }

    [HttpDelete("items/{itemId:guid}/availabilities/{availabilityId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAvailability(
        Guid itemId,
        Guid availabilityId,
        CancellationToken cancellationToken)
    {
        await _menuService.DeleteAvailabilityAsync(itemId, availabilityId, cancellationToken);
        return NoContent();
    }
}
