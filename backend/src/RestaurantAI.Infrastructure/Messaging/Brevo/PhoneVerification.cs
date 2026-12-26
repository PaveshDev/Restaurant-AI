using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Messaging.Brevo;

public sealed class PhoneVerification(IQrTenantResolver resolver, ITenantContext scope,
    ApplicationDbContext db, NotificationService service, IPhoneNumberNormalizer normalizer) : IPhoneVerification
{
    public async Task Request(string token, string phone, bool consent, CancellationToken ct)
    {
        var table = await resolver.ResolveByTokenAsync(token, ct) ?? throw new NotFoundException("Table unavailable.");
        scope.SetTenant(table.TenantId, table.RestaurantId);
        if (!table.RequirePhoneVerification || !consent) throw new DomainException("SMS verification consent required.");
        var address = normalizer.NormalizeToE164(phone, table.DefaultCountryCode);
        var hash = PhoneChallenge.Digest(address);
        var code = RandomNumberGenerator.GetInt32(1000000).ToString("D6");
        var id = await service.Locked(async () =>
        {
            var now = service.Now;
            var challenges = db.PhoneChallenges.Where(p => p.PhoneHash == hash);
            if (await challenges.AnyAsync(p => p.CreatedAtUtc > now.AddMinutes(-1), ct) ||
                await challenges.CountAsync(p => p.CreatedAtUtc > now.AddHours(-1), ct) >= 5)
                throw new DomainException("Wait before requesting another code.");
            foreach (var old in await challenges.Where(p => !p.Consumed && p.ExpiresUtc > now).ToListAsync(ct))
                old.Invalidate();
            var challenge = new PhoneChallenge(table.TenantId, table.TableId, address, code, now);
            db.PhoneChallenges.Add(challenge);
            var customer = await db.Customers.Where(c => c.Phone == address).Select(c => (Guid?)c.Id).SingleOrDefaultAsync(ct);
            if (customer.HasValue)
                db.CustomerConsents.Add(new CustomerConsent(table.TenantId, customer.Value, ConsentType.TransactionalMessages,
                    true, now, "v1", "Send me a one-time verification code", "OTP", null));
            return await service.Queue(customer, challenge.Id, NotificationKind.PhoneVerificationCode,
                ConsentType.MarketingSms, challenge.Id.ToString(), now, ct);
        }, ct);
        var result = await service.Dispatch(id, ct, new DirectMessage(address, code, consent, false));
        if (result.Status != "Sent") throw new DomainException(result.Status == "DryRun"
            ? "Dry run is active. Verification messages are disabled." : "Verification is unavailable. Please ask your server.");
    }

    public Task<bool> Verify(QrResolvedTable table, string phone, string? code, CancellationToken ct)
    {
        scope.SetTenant(table.TenantId, table.RestaurantId);
        return service.Locked(async () =>
        {
            var hash = PhoneChallenge.Digest(phone);
            var challenge = await db.PhoneChallenges.Where(p => p.PhoneHash == hash && p.TableId == table.TableId)
                .OrderByDescending(p => p.CreatedAtUtc).FirstOrDefaultAsync(ct);
            if (challenge == null || code == null) return false;
            var sent = await db.Notifications.AnyAsync(n => n.ReferenceId == challenge.Id &&
                db.NotificationLogs.Any(l => l.NotificationId == n.Id &&
                    (l.State == NotificationState.Sent || l.State == NotificationState.Delivered)), ct);
            return sent && challenge.Verify(code, service.Now);
        }, ct);
    }
}
