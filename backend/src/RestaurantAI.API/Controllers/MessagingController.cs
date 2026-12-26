using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantAI.Application.Features.Notifications;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Infrastructure.Messaging.Brevo;

namespace RestaurantAI.API.Controllers;

[ApiController, Authorize(Roles = "RestaurantOwner,RestaurantManager"), Route("api")]
[Produces("application/json"), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(403)]
public sealed class MessagingController(MessagingAdmin admin) : ControllerBase
{
    [HttpGet("notifications/settings"), ProducesResponseType(typeof(SettingsView), 200)]
    public Task<SettingsView> Settings(CancellationToken ct) => admin.Settings(null, ct);

    [HttpPut("notifications/settings"), ProducesResponseType(typeof(SettingsView), 200)]
    public Task<SettingsView> Update(MessagingSettings settings, CancellationToken ct) => admin.Settings(settings, ct);

    [HttpGet("notifications/usage"), ProducesResponseType(typeof(Usage), 200)]
    public Task<Usage> Usage(CancellationToken ct) => admin.Usage(ct);

    [HttpGet("notifications"), ProducesResponseType(typeof(List<MessageRow>), 200)]
    public Task<List<MessageRow>> Logs(CancellationToken ct, int page = 1, string? type = null,
        string? channel = null, string? status = null, DateOnly? date = null) => admin.Logs(page, type, channel, status, date, ct);

    [HttpGet("notification-templates"), ProducesResponseType(typeof(List<TemplateDto>), 200)]
    public Task<List<TemplateDto>> Templates(CancellationToken ct) => admin.List(ct);

    [HttpPut("notification-templates"), ProducesResponseType(typeof(TemplateDto), 200)]
    public Task<TemplateDto> Save(TemplateDto template, CancellationToken ct) => admin.Save(template, ct);

    [HttpPost("notification-templates/preview"), ProducesResponseType(typeof(Rendered), 200)]
    public Task<Rendered> Preview(TemplateDto template, CancellationToken ct) => admin.Preview(template, ct);

    [HttpPost("notification-templates/test-send"), EnableRateLimiting("staff-send"), ProducesResponseType(typeof(SendResult), 200), ProducesResponseType(429)]
    public Task<SendResult> Test(TestMessage request, CancellationToken ct) => admin.Test(request, ct);
}

public record VerificationRequest(string Phone, bool Consent);
[ApiController, AllowAnonymous, Route("api/public/scan/{qrToken}/otp")]
public sealed class VerificationController(IPhoneVerification verification) : ControllerBase
{
    [HttpPost, ProducesResponseType(204), ProducesResponseType(400), ProducesResponseType(404), ProducesResponseType(429)]
    public async Task<IActionResult> RequestCode(string qrToken, VerificationRequest request, CancellationToken ct)
    {
        await verification.Request(qrToken, request.Phone, request.Consent, ct);
        return NoContent();
    }
}
