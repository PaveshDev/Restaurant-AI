using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Application.Features.Menu;

namespace RestaurantAI.API.Controllers;

[ApiController]
[Route("api/public/scan")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class PublicScanController : ControllerBase
{
    private readonly IPublicScanService _publicScanService;
    private readonly IChatService _chatService;

    public PublicScanController(IPublicScanService publicScanService, IChatService chatService)
    {
        _publicScanService = publicScanService;
        _chatService = chatService;
    }

    [HttpGet("{qrToken}")]
    [ProducesResponseType(typeof(PublicScanInfoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicScanInfoDto>> GetScanInfo(
        string qrToken,
        CancellationToken cancellationToken) =>
        Ok(await _publicScanService.GetScanInfoAsync(qrToken, cancellationToken));

    [HttpPost("{qrToken}/signup")]
    [ProducesResponseType(typeof(PublicSignupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PublicSignupResponse>> Signup(
        string qrToken,
        [FromBody] PublicSignupRequest request,
        CancellationToken cancellationToken)
    {
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _publicScanService.SignupAsync(qrToken, request, clientIp, cancellationToken);
        if (Guid.TryParse(Request.Headers["X-Visit-Session"], out var session))
        {
            Response.Cookies.Append("visit-" + session, result.VisitId.ToString(), new CookieOptions
            {
                HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Strict,
                Path = "/api/public/scan/" + qrToken, MaxAge = TimeSpan.FromHours(4)
            });
        }
        return Ok(result);
    }

    [HttpGet("{qrToken}/menu")]
    [ProducesResponseType(typeof(PublicMenuDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicMenuDto>> GetPublicMenu(
        string qrToken,
        CancellationToken cancellationToken) =>
        Ok(await _publicScanService.GetPublicMenuAsync(qrToken, cancellationToken));

    [HttpPost("{qrToken}/chat")]
    [ProducesResponseType(typeof(PublicChatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PublicChatResponse>> SendChatMessage(
        string qrToken,
        [FromBody] PublicChatRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _chatService.SendMessageAsync(qrToken, request, cancellationToken));

    [HttpGet("{qrToken}/chat/{conversationId:guid}")]
    [ProducesResponseType(typeof(PublicChatHistoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicChatHistoryResponse>> GetChatHistory(
        string qrToken,
        Guid conversationId,
        CancellationToken cancellationToken) =>
        Ok(await _chatService.GetHistoryAsync(qrToken, conversationId, cancellationToken));
}
