using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Application.Features.Notifications;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Messaging.Brevo;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Services;

public sealed class StaffService(ApplicationDbContext db, ITenantContext scope, IPasswordHasher hasher,
    NotificationService notifications, IEmailSender mail, IConfiguration config, IHostEnvironment environment)
{
    IQueryable<User> Team => db.Users.Where(x => x.TenantId == scope.TenantId &&
        (x.Role == UserRole.RestaurantManager || x.Role == UserRole.RestaurantStaff ||
         x.Role == UserRole.Kitchen || x.Role == UserRole.Cashier));

    public async Task<object> List() => await Team.OrderBy(x => x.Email)
        .Select(x => new { x.Id, x.Email, x.ServiceArea, x.LastLoginAtUtc, role = x.CashierAccess && x.Role == UserRole.RestaurantStaff ? "Cashier" : x.Role.ToString(), x.IsActive }).ToListAsync();

    public record Member(string Email, string Role, string? Password = null, string? ServiceArea = null);
    static string? Area(Member input)
    {
        if (input.Role != "RestaurantStaff" || string.IsNullOrWhiteSpace(input.ServiceArea)) return null;
        if (!RestaurantTable.Areas.Contains(input.ServiceArea)) throw new DomainException("Choose a valid service area.");
        return input.ServiceArea;
    }
    static UserRole StaffRole(string role) => role switch
    {
        "RestaurantStaff" => UserRole.RestaurantStaff,
        "Kitchen" => UserRole.Kitchen,
        "Cashier" => UserRole.Cashier,
        "RestaurantManager" => UserRole.RestaurantManager,
        _ => throw new DomainException("Choose a staff or manager role.")
    };

    async Task Revoke(User user)
    {
        foreach (var token in await db.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAtUtc == null).ToListAsync())
            token.Revoke();
        foreach (var link in await db.Set<AccessLink>().Where(x => x.UserId == user.Id && !x.Used).ToListAsync())
            link.Used = true;
    }

    async Task<string> Link(User user, bool invite)
    {
        var token = LoyaltyAccount.Token();
        db.Add(new AccessLink { UserId = user.Id, Digest = PhoneChallenge.Digest(token), Invitation = invite,
            ExpiresUtc = DateTime.UtcNow.AddMinutes(invite ? 1440 : 30) });
        await db.SaveChangesAsync();
        return (config["FRONTEND_URL"] ?? "http://localhost:5173").TrimEnd('/') + "/access/" + token;
    }

    public Task<object> Invite(Member input, CancellationToken ct) => notifications.Locked<object>(async () =>
    {
        var address = input.Email.Trim().ToLowerInvariant();
        if (!System.Net.Mail.MailAddress.TryCreate(address, out var parsed) || address != parsed.Address || address.Length > 254)
            throw new DomainException("Enter a valid email.");
        var role = StaffRole(input.Role);
        var user = await db.Users.SingleOrDefaultAsync(x => x.Email == address,ct);
        if (user == null)
        {
            user = new User(scope.TenantId,address,hasher.Hash(LoyaltyAccount.Token()),"Team","Member",role);
            user.Deactivate();
            db.Add(user);
        }
        else
        {
            if (user.TenantId != scope.TenantId || user.IsActive) throw new ConflictException("Address unavailable.");
            user.SetStaffRole(role);
            await Revoke(user);
        }
        user.ServiceArea = Area(input);
        user.CashierAccess = input.Role == "Cashier";
        if (input.Password is not null)
        {
            ValidatePassword(input.Password);
            user.SetPassword(hasher.Hash(input.Password), true);
            return new { activated = true };
        }
        return new { url = await Link(user,true) };
    },ct);

    public Task<bool> Update(Guid id, Member input, CancellationToken ct) => notifications.Locked(async () =>
    {
        var member = await Team.SingleOrDefaultAsync(x => x.Id == id,ct) ?? throw new NotFoundException("Member unavailable.");
        var area = Area(input);
        if ((member.ServiceArea != area || input.Role != "RestaurantStaff") &&
            await db.Set<Seating>().AnyAsync(s => s.WaiterId == id && s.ClosedUtc == null, ct))
            throw new ConflictException("Reassign open tables before changing this waiter?s access.");
        member.ServiceArea = area;
        if (input.Role == "Inactive") member.Deactivate();
        else member.SetStaffRole(StaffRole(input.Role));
        member.CashierAccess = input.Role == "Cashier";
        await Revoke(member);
        return true;
    },ct);

    public record Recovery(string Email);
    public async Task Reset(Recovery input, CancellationToken ct)
    {
        var email = input.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(x => x.Email == email && x.IsActive && x.Role != UserRole.SuperAdmin, ct);
        if (user != null && !notifications.SandboxWelcomeOnly && !notifications.DryRun && (environment.IsProduction() || notifications.Allowed(email)))
        {
            var url = await Link(user,false);
            var text = "Set your RestaurantAI password within 30 minutes using " + url;
            await mail.SendEmail(new Delivery(email,new Rendered("Reset your password", text,
                System.Net.WebUtility.HtmlEncode(text),"Unicode",0,null),null),ct);
        }

    }

    public record Password(string Token, string NewPassword);
    private static void ValidatePassword(string value)
    {
        if (value.Length is < 12 or > 128 || string.IsNullOrWhiteSpace(value))
            throw new DomainException("Use 12 to 128 characters.");
    }

    public async Task<bool> Accept(Password input)
    {
        ValidatePassword(input.NewPassword);
        var digest = PhoneChallenge.Digest(input.Token);
        var link = await db.Set<AccessLink>().SingleOrDefaultAsync(x => x.Digest == digest && !x.Used && x.ExpiresUtc > DateTime.UtcNow)
            ?? throw new DomainException("Link expired or already used.");
        var user = await db.Users.SingleAsync(x => x.Id == link.UserId);
        if (user.Role == UserRole.SuperAdmin || user.IsActive == link.Invitation) throw new DomainException("Link unavailable.");
        await Revoke(user);
        user.SetPassword(hasher.Hash(input.NewPassword),link.Invitation);
        await db.SaveChangesAsync();
        return true;
    }
}
