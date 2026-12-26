using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Infrastructure.Messaging.Brevo;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.IntegrationTests;

public sealed partial class PublicScanAndIsolationIntegrationTests
{
    [Fact]
    public async Task PasswordRecoveryRejectsExpiredAndReusedLinksAndRevokesSessions()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        await SeedTenantAsync(factory,"Recovery","recovery","One",true);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.SingleAsync();
        var valid = LoyaltyAccount.Token();
        var expired = LoyaltyAccount.Token();
        db.Add(new AccessLink {UserId=user.Id,Digest=PhoneChallenge.Digest(valid),ExpiresUtc=DateTime.UtcNow.AddMinutes(30)});
        db.Add(new AccessLink {UserId=user.Id,Digest=PhoneChallenge.Digest(expired),ExpiresUtc=DateTime.UtcNow.AddMinutes(-1)});
        db.Add(new RefreshToken(user.Id,LoyaltyAccount.Token(),DateTime.UtcNow.AddDays(1)));
        await db.SaveChangesAsync();
        using var client = factory.CreateClient();
        foreach (var email in new[] { user.Email, "missing@example.test" })
            Assert.Equal(HttpStatusCode.Accepted,(await client.PostAsJsonAsync("/api/staff/reset",new {email})).StatusCode);
        var newPassword = LoyaltyAccount.Token();
        Task<HttpResponseMessage> Redeem(string token) =>
            client.PostAsJsonAsync("/api/staff/access",new {token,newPassword});
        Assert.Equal(HttpStatusCode.BadRequest,(await Redeem(expired)).StatusCode);
        (await Redeem(valid)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest,(await Redeem(valid)).StatusCode);
        Assert.NotNull((await db.RefreshTokens.AsNoTracking().SingleAsync()).RevokedAtUtc);
        (await client.PostAsJsonAsync("/api/auth/login",new {user.Email,password=newPassword})).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task InvitesAreSingleUseAndStaffCannotEscalateOrKeepAccess()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var a = await SeedTenantAsync(factory,"West","west","One",true);
        var b = await SeedTenantAsync(factory,"East","east","Two",true);
        using var owner = factory.CreateClient();
        using var staff = factory.CreateClient();
        using var second = factory.CreateClient();
        owner.DefaultRequestHeaders.Authorization = new("Bearer",a.OwnerJwt);
        second.DefaultRequestHeaders.Authorization = new("Bearer",b.OwnerJwt);
        var member = new {email="service@example.test",role="RestaurantStaff"};
        var invite = await owner.PostAsJsonAsync("/api/staff",member);
        invite.EnsureSuccessStatusCode();
        var token = (await invite.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString()!.Split('/').Last();
        var password = Guid.NewGuid().ToString("N");
        var body = new {token,newPassword=password};
        (await staff.PostAsJsonAsync("/api/staff/access",body)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest,(await staff.PostAsJsonAsync("/api/staff/access",body)).StatusCode);
        var login = await staff.PostAsJsonAsync("/api/auth/login",new {member.email,password});
        login.EnsureSuccessStatusCode();
        var auth = await login.Content.ReadFromJsonAsync<JsonElement>();
        staff.DefaultRequestHeaders.Authorization = new("Bearer",auth.GetProperty("accessToken").GetString());
        var path = "/api/staff/"+auth.GetProperty("user").GetProperty("id").GetGuid();
        (await staff.GetAsync("/api/loyalty/settings")).EnsureSuccessStatusCode();
        foreach (var route in new[]{"/api/staff","/api/platform","/api/insights","/api/dining/register"})
            Assert.Equal(HttpStatusCode.Forbidden,(await staff.GetAsync(route)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await second.PatchAsJsonAsync(path,member)).StatusCode);
        (await owner.PatchAsJsonAsync(path,new {member.email,role="Inactive"})).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden,(await staff.GetAsync("/api/loyalty/settings")).StatusCode);
        staff.DefaultRequestHeaders.Authorization = null;
        var refresh = new {refreshToken=auth.GetProperty("refreshToken").GetString()};
        Assert.Equal(HttpStatusCode.BadRequest,(await staff.PostAsJsonAsync("/api/auth/refresh",refresh)).StatusCode);
    }

    [Fact]
    public async Task SuspensionBlocksQrOrderingTrackingReferralsWalletAndJobs()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var a = await SeedTenantAsync(factory,"West","west","One",true);
        using var guest = factory.CreateClient();
        var scan = "/api/public/scan/"+a.QrToken;
        var receipt = await Place(guest,a);
        using var request = factory.Services.CreateScope();
        var db = request.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        request.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(a.TenantId);
        var customer = new Customer(a.TenantId,"Mary","+94771234567",null,null,CustomerSource.Qr,DateTime.UtcNow);
        db.Add(customer);
        var account = new LoyaltyAccount(customer) {Wallet=LoyaltyAccount.Token(),ReferralToken=LoyaltyAccount.Token()};
        db.Add(account);
        var tenant = await db.Tenants.SingleAsync(x=>x.Id==a.TenantId);
        tenant.UpdateStatus(TenantStatus.Suspended);
        await db.SaveChangesAsync();
        foreach (var path in new[]{scan,scan+"/menu","/api/public/orders/"+receipt.TrackingToken,
            "/api/public/refer/"+account.ReferralToken,"/api/public/wallet/"+account.Wallet})
            Assert.Equal(HttpStatusCode.NotFound,(await guest.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await guest.PostAsJsonAsync(scan+"/orders",new {items=Array.Empty<object>()})).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await guest.PostAsJsonAsync(scan+"/chat",new {message="What is available?"})).StatusCode);
        await request.ServiceProvider.GetRequiredService<NotificationJobs>().RunTenant(a.TenantId,default);
        Assert.Null((await db.Restaurants.SingleAsync()).LastMessagingScan);
        Assert.Empty(await db.NotificationLogs.ToListAsync());
    }
}
