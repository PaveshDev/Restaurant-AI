using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Features.Notifications;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Messaging.Brevo;

public record MessageRow(Guid Id, string Type, string Channel, string Status, string Recipient, int Attempts,
    string? Reason, int Segments, string? Encoding, DateTime CreatedAtUtc);
public record TestMessage(string Type, string Channel, string Recipient, bool Consent);
public record SettingsView(MessagingSettings Settings, bool DryRun);
public sealed class MessagingAdmin(ApplicationDbContext db, NotificationService service)
{
    public async Task<SettingsView> Settings(MessagingSettings? input, CancellationToken ct)
    {
        var r = await service.RestaurantAsync(ct);
        if (input != null)
        {
            r.ConfigureMessaging(input);
            await db.SaveChangesAsync(ct);
        }
        return new(r.Messaging(), service.DryRun);
    }

    public async Task<Usage> Usage(CancellationToken ct) => await service.UsageAsync(await service.RestaurantAsync(ct), ct);

    public async Task<List<TemplateDto>> List(CancellationToken ct)
    {
        var r = await service.RestaurantAsync(ct);
        var result = new List<TemplateDto>();
        foreach (var kind in Templates.Names.Keys)
            foreach (var channel in Templates.Channels)
                result.Add(await service.Template(r, kind, channel, ct));
        return result;
    }

    public Task<TemplateDto> Save(TemplateDto input, CancellationToken ct) => service.Locked(async () =>
    {
        Templates.Validate(input);
        var restaurant = await service.RestaurantAsync(ct);
        var channel = Templates.Channel(input.Channel);
        var kind = Templates.Kind(input.Type);
        var template = await db.NotificationTemplates.FirstOrDefaultAsync(t => t.RestaurantId == restaurant.Id &&
            t.Kind == kind && t.Channel == channel, ct);
        if (template == null)
        {
            template = new NotificationTemplate(restaurant, kind, channel);
            db.NotificationTemplates.Add(template);
        }
        template.Edit(input.Subject, input.Body, input.Active);
        return input;
    }, ct);

    public async Task<Rendered> Preview(TemplateDto template, CancellationToken ct)
    {
        var restaurant = await service.RestaurantAsync(ct);
        var kind = Templates.Kind(template.Type);
        var review = kind == NotificationKind.ReviewInvitation;
        var otp = kind == NotificationKind.PhoneVerificationCode;
        return Templates.Render(template, restaurant.Name, "Mary", "Appetizer", review ? "" : otp ? "123456" : "SAMPLE",
            review || otp ? "" : "2027-01-14", review ? "https://example.org/review" : "", "https://example.org/unsubscribe",
            restaurantSlug: restaurant.Slug);
    }

    public async Task<SendResult> Test(TestMessage request, CancellationToken ct)
    {
        if (!request.Consent || !service.Allowed(request.Recipient))
            throw new DomainException("Use your allowlisted test recipient and confirm consent.");
        var kind = Templates.Kind(request.Type);
        var channel = Templates.Channel(request.Channel);
        if (kind == NotificationKind.PhoneVerificationCode) throw new DomainException("Use the signup verification flow.");
        var sms = channel == ConsentType.MarketingSms;
        if (sms ? !System.Text.RegularExpressions.Regex.IsMatch(request.Recipient, @"^\+[1-9][0-9]{6,14}$") :
            !System.Net.Mail.MailAddress.TryCreate(request.Recipient, out _)) throw new DomainException("Check recipient format.");
        var customer = await db.Customers.Where(c => sms ? c.Phone == request.Recipient : c.Email == request.Recipient.ToLower())
            .Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);
        var id = await service.Locked(() => service.Queue(customer, null, kind, channel, Guid.NewGuid().ToString(), service.Now, ct), ct);
        return await service.Dispatch(id, ct, new DirectMessage(request.Recipient, "SAMPLE", true, true));
    }

    public async Task<List<MessageRow>> Logs(int page, string? type, string? channel, string? status, DateOnly? date, CancellationToken ct)
    {
        if (page is < 1 or > 100000) throw new DomainException("Invalid page.");
        var query = db.NotificationLogs.AsNoTracking();
        if (!string.IsNullOrEmpty(type))
        {
            var kind = Templates.Kind(type);
            query = query.Where(l => l.Kind == kind);
        }
        if (!string.IsNullOrEmpty(channel))
        {
            var medium = Templates.Channel(channel);
            query = query.Where(l => l.Channel == medium);
        }
        if (!string.IsNullOrEmpty(status))
        {
            if (!Enum.TryParse<NotificationState>(status, out var state)) throw new DomainException("Invalid status.");
            query = query.Where(l => l.State == state);
        }
        if (date.HasValue)
        {
            var start = date.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(l => l.CreatedAtUtc >= start && l.CreatedAtUtc < start.AddDays(1));
        }
        var rows = await query.OrderByDescending(l => l.CreatedAtUtc).ThenBy(l => l.Id).Skip((page - 1) * 30).Take(30).ToListAsync(ct);
        return rows.Select(l => new MessageRow(l.Id, Templates.Names[l.Kind], Templates.ChannelName(l.Channel),
            l.State.ToString(), l.MaskedRecipient ?? "***", l.Attempts, l.Reason, l.Segments, l.EncodingName, l.CreatedAtUtc)).ToList();
    }
}
