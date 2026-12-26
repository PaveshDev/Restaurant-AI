using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using RestaurantAI.Application.Features.Notifications;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Messaging.Brevo;

public sealed class BrevoSender(HttpClient client, IConfiguration config) : ISmsSender, IEmailSender
{
    public Task<DeliveryResult> SendEmail(Delivery delivery, CancellationToken ct)
    {
        var address = config["BREVO_SENDER_EMAIL"];
        if (!System.Net.Mail.MailAddress.TryCreate(address, out _))
            return Task.FromResult(new DeliveryResult(NotificationState.Failed));
        var message = delivery.Content;
        var headers = new Dictionary<string,string>();
        if (message.Unsubscribe != null)
        {
            headers["List-Unsubscribe"] = $"<{message.Unsubscribe}>";
            headers["List-Unsubscribe-Post"] = "List-Unsubscribe=One-Click";
        }
        return Send("smtp/email", new
        {
            sender = new { name = message.EmailSenderName ?? config["BREVO_SENDER_NAME"] ?? "RestaurantAI", email = address },
            to = new[] { new { email = delivery.Recipient } },
            subject = message.Subject, textContent = message.Text, htmlContent = message.Html, headers
        }, ct);
    }

    public Task<DeliveryResult> SendSms(Delivery delivery, CancellationToken ct)
    {
        var sender = delivery.Sender ?? config["BREVO_SMS_SENDER"];
        if (sender == null || !Restaurant.ValidSender(sender))
            return Task.FromResult(new DeliveryResult(NotificationState.Failed));
        return Send("transactionalSMS/send", new
        {
            sender, recipient = delivery.Recipient.TrimStart('+'), content = delivery.Content.Text,
            type = delivery.MarketingSms ? "marketing" : "transactional"
        }, ct);
    }

    private async Task<DeliveryResult> Send(string path, object payload, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(config["BREVO_API_KEY"])) return new(NotificationState.Failed);
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("api-key", config["BREVO_API_KEY"]);
        request.Content = JsonContent.Create(payload);
        try
        {
            using var response = await client.SendAsync(request, ct);
            var status = (int)response.StatusCode;
            if (status == 429) return new(NotificationState.RateLimited, status);
            if (!response.IsSuccessStatusCode)
                return new(status >= 500 || status == 408 ? NotificationState.Unknown : NotificationState.Failed, status);
            using var result = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (result.RootElement.ValueKind != JsonValueKind.Object ||
                !result.RootElement.TryGetProperty("messageId", out var value)) return new(NotificationState.Unknown, status);
            if (value.ValueKind is not (JsonValueKind.Number or JsonValueKind.String) || string.IsNullOrWhiteSpace(value.ToString()))
                return new(NotificationState.Unknown, status);
            return new(NotificationState.Sent, status, value.ToString().Trim('<', '>'));
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or IOException)
        {
            return new(NotificationState.Unknown);
        }
    }
}
