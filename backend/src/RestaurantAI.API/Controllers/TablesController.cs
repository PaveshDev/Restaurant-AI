using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAI.Application.Features.Tables;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{nameof(UserRole.RestaurantOwner)},{nameof(UserRole.RestaurantManager)}")]
[Produces("application/json")]
public sealed class TablesController : ControllerBase
{
    private readonly ITableService _tableService;

    public TablesController(ITableService tableService)
    {
        _tableService = tableService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<TableDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TableDto>>> List(
        [FromQuery] Guid? branchId,
        CancellationToken cancellationToken)
    {
        var tables = await _tableService.ListAsync(branchId, cancellationToken);
        return Ok(tables);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TableDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var table = await _tableService.GetByIdAsync(id, cancellationToken);
        return Ok(table);
    }

    [HttpPost]
    [ProducesResponseType(typeof(TableDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TableDto>> Create(
        [FromBody] CreateTableRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _tableService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(TableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TableDto>> Update(
        Guid id,
        [FromBody] UpdateTableRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _tableService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _tableService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/rotate-qr")]
    [ProducesResponseType(typeof(TableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TableDto>> RotateQrToken(Guid id, CancellationToken cancellationToken)
    {
        var updated = await _tableService.RotateQrTokenAsync(id, cancellationToken);
        return Ok(updated);
    }

    [HttpGet("{id:guid}/qr")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetQrImage(
        Guid id,
        [FromQuery] string format = "png",
        CancellationToken cancellationToken = default)
    {
        var result = await _tableService.GetQrImageAsync(id, format, cancellationToken);
        return File(result.Content, result.ContentType, result.FileName);
    }
}
