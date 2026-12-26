using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantAI.Infrastructure.Messaging.Brevo;

namespace RestaurantAI.API.Controllers;

[ApiController, AllowAnonymous, Route("api/public/notifications/unsubscribe/{token}")]
[Route("api/public/unsubscribe/{token}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationPreferencesController(NotificationPreferences preferences) : ControllerBase
{
    private ContentResult Page(string name, string body)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return Content($"""
            <!doctype html><html lang="en"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Restaurant offers</title><main style="font:1rem system-ui;margin:3rem auto;padding:1rem;max-width:28rem">
            <strong>{WebUtility.HtmlEncode(name)}</strong>{body}</main></html>
            """, "text/html");
    }

    [HttpGet, Produces("text/html"), ProducesResponseType(200), ProducesResponseType(404)]
    public async Task<ContentResult> Confirm(string token, CancellationToken ct) =>
        Page(await preferences.Name(token, ct), """
            <h1>Stop restaurant offers?</h1><p>This applies to the channel that sent this message.</p>
            <form method="post"><button style="font:inherit;padding:.75rem">Unsubscribe</button></form>
            """);

    [HttpPost, Produces("text/html"), ProducesResponseType(200), ProducesResponseType(404)]
    public async Task<ContentResult> Unsubscribe(string token, CancellationToken ct)
    {
        var name = await preferences.Name(token, ct);
        await preferences.Unsubscribe(token, ct);
        return Page(name, "<h1>You're unsubscribed.</h1><p>We have stopped offers on this channel.</p>");
    }
}

[ApiController, AllowAnonymous, Route("api/webhooks/brevo"), EnableRateLimiting("webhooks")]
public sealed class BrevoWebhookController(NotificationPreferences preferences, IConfiguration config) : ControllerBase
{
    [HttpPost, RequestSizeLimit(65536), ProducesResponseType(204), ProducesResponseType(401), ProducesResponseType(429)]
    public async Task<IActionResult> Handle(CancellationToken ct)
    {
        var secret = config["BREVO_WEBHOOK_SECRET"];
        if (string.IsNullOrWhiteSpace(secret) || !CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Request.Headers.Authorization.ToString()), Encoding.UTF8.GetBytes("Bearer " + secret)))
            return Unauthorized();
        try
        {
            using var payload = await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct);
            var root = payload.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return BadRequest();
            string Read(string key) => root.TryGetProperty(key, out var value) ? value.ToString() : "";
            var id = Read("message-id");
            if (id == "") id = Read("messageId");
            var action = Read("msg_status");
            if (action == "") action = Read("event");
            if (id.Length is > 0 and <= 256) await preferences.Webhook(id.Trim('<', '>'), action, ct);
            return NoContent();
        }
        catch (JsonException) { return BadRequest(); }
    }
}
