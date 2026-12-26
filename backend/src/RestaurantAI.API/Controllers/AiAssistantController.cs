using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.API.Controllers;

[ApiController]
[Route("api/ai")]
[Authorize(Roles = $"{nameof(UserRole.RestaurantOwner)},{nameof(UserRole.RestaurantManager)}")]
[Produces("application/json")]
public sealed class AiAssistantController : ControllerBase
{
    private readonly IAiSettingsService _settingsService;
    private readonly IRestaurantKnowledgeService _knowledgeService;

    public AiAssistantController(
        IAiSettingsService settingsService,
        IRestaurantKnowledgeService knowledgeService)
    {
        _settingsService = settingsService;
        _knowledgeService = knowledgeService;
    }

    [HttpGet("settings")]
    [ProducesResponseType(typeof(AiSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AiSettingsDto>> GetSettings(CancellationToken cancellationToken) =>
        Ok(await _settingsService.GetSettingsAsync(cancellationToken));

    [HttpPut("settings")]
    [ProducesResponseType(typeof(AiSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AiSettingsDto>> UpdateSettings(
        [FromBody] UpdateAiSettingsRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _settingsService.UpdateSettingsAsync(request, cancellationToken));

    [HttpGet("usage")]
    [ProducesResponseType(typeof(AiUsageSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AiUsageSummaryDto>> GetUsage(CancellationToken cancellationToken) =>
        Ok(await _settingsService.GetUsageSummaryAsync(cancellationToken));

    [HttpGet("knowledge")]
    [ProducesResponseType(typeof(IReadOnlyList<RestaurantKnowledgeDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RestaurantKnowledgeDto>>> ListKnowledge(CancellationToken cancellationToken) =>
        Ok(await _knowledgeService.ListAsync(cancellationToken));

    [HttpPost("knowledge")]
    [ProducesResponseType(typeof(RestaurantKnowledgeDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RestaurantKnowledgeDto>> CreateKnowledge(
        [FromBody] UpsertRestaurantKnowledgeRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _knowledgeService.CreateAsync(request, cancellationToken);
        return Created(string.Empty, created);
    }

    [HttpPut("knowledge/{id:guid}")]
    [ProducesResponseType(typeof(RestaurantKnowledgeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RestaurantKnowledgeDto>> UpdateKnowledge(
        Guid id,
        [FromBody] UpsertRestaurantKnowledgeRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _knowledgeService.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("knowledge/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteKnowledge(Guid id, CancellationToken cancellationToken)
    {
        await _knowledgeService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
