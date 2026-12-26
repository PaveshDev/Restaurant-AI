using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RestaurantAI.Application.Features.Notifications;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Infrastructure.Messaging.Brevo;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.IntegrationTests;

public sealed partial class PublicScanAndIsolationIntegrationTests
{
    [Fact]
    public void LotusWelcome_EncodesRewardAndPreservesOtherTemplates()
    {
        var template = new TemplateDto("WelcomeReward", "Email", "Welcome", "Hi {{customerFirstName}},\n\nThanks for joining {{restaurantName}}.\n\nYour welcome reward is {{rewardTitle}}.\nReward code: {{rewardCode}}\nValid until {{expiryDate}}.\n\nShow this code to the cashier before paying on your next visit.");
        Rendered Preview(TemplateDto input, string slug = "lotus-grove-colombo") =>
            Templates.Render(input, "Restaurant", "<Guest>", "Tea & Cake", "ABC123", "2027-01-25 18:30",
                "", "https://example.test/leave?a=1&b=2", restaurantSlug: slug);
        var mail = Preview(template);
        Assert.Contains("Welcome, &lt;Guest&gt;", mail.Html);
        Assert.Contains("Tea &amp; Cake", mail.Html);
        Assert.Contains("ABC123", mail.Html);
        Assert.Contains("25 Jan 2027 at 6:30 PM", mail.Html);
        Assert.Contains("https://example.test/leave?a=1&amp;b=2", mail.Html);
        Assert.Contains("Reward code: ABC123", mail.Text);
        Assert.Contains("Custom greeting", Preview(template with { Body = "Custom greeting" }).Html);
        var other = Preview(template, "cafe");
        Assert.Null(other.EmailSenderName);
        Assert.DoesNotContain("Lotus Grove", other.Html);
    }

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class BrevoHandler : HttpMessageHandler
    {
        public List<(string Path, JsonElement Content)> Calls { get; } = [];
        public HttpStatusCode Status { get; set; } = HttpStatusCode.Created;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.True(request.Headers.Contains("api-key"));
            Calls.Add((request.RequestUri!.AbsolutePath, await request.Content!.ReadFromJsonAsync<JsonElement>(ct)));
            return new HttpResponseMessage(Status) { Content = JsonContent.Create(new { messageId = 122 + Calls.Count }) };
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task WelcomeDelivery_RespectsRolloutAndSandboxLimits(bool enableSms, bool rollout)
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var seed = await SeedTenantAsync(factory, "Lotus Grove Colombo", "lotus-grove-colombo", "Table 1", true);
        using var diner = factory.CreateClient();
        foreach (var (email, phone) in new[] { ("guest@example.test", "0771234567"), ("other@example.test", "0771234568") })
        {
            var response = await diner.PostAsJsonAsync($"/api/public/scan/{seed.QrToken}/signup", new
            {
                name = "Test Guest", phone, email, birthday = new DateOnly(2000, 4, 10), marketingEmailOptIn = !rollout, marketingSmsOptIn = true
            });
            response.EnsureSuccessStatusCode();
        }
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        tenant.SetTenant(seed.TenantId);
        var restaurant = await db.Restaurants.SingleAsync();
        var hour = NotificationService.Local(restaurant, DateTime.UtcNow).Hour;
        restaurant.ConfigureMessaging(restaurant.Messaging() with { QuietStart = 0, QuietEnd = rollout ? 23 : 0 });
        if (rollout && hour == 23)
            restaurant.ConfigureMessaging(restaurant.Messaging() with { QuietStart = 22, QuietEnd = 6 });
        await db.SaveChangesAsync();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["BREVO_ENABLED"] = "true", ["Notifications:DryRun"] = "false",
            ["Notifications:SandboxWelcomeOnly"] = (!rollout).ToString(), ["Notifications:SandboxRestaurant"] = restaurant.Slug,
            ["Notifications:WelcomeEmailOnlyFromUtc"] = rollout ? DateTime.UtcNow.AddHours(-1).ToString("O") : null,
            ["Notifications:AllowedTestRecipients:0"] = "other@example.test",
            ["NOTIFICATIONS_ALLOWED_RECIPIENTS"] = "guest@example.test",
            ["Notifications:SandboxPhone"] = enableSms ? "+94771234567" : "",
            ["BREVO_SMS_SENDER"] = "Cafe",
            ["BREVO_API_KEY"] = "test-only", ["BREVO_SENDER_EMAIL"] = "hello@example.test"
        }).Build();
        var handler = new BrevoHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.brevo.com/v3/") };
        var sender = new BrevoSender(http, config);
        var service = new NotificationService(db, tenant, config, scope.ServiceProvider.GetRequiredService<IHostEnvironment>(),
            TimeProvider.System, new ConsentGate(), sender, sender);
        var job = new NotificationJobs(db, tenant, service,
            new BirthdayService(db, service, scope.ServiceProvider.GetRequiredService<IRewardCodeGenerator>()),
            new RewardReminderService(db, service), new RewardExpiryService(db));
        await job.RunTenant(seed.TenantId, default);
        foreach (var id in await db.Notifications.Select(n => n.Id).ToListAsync())
            await job.Deliver(seed.TenantId, id, default);
        if (rollout)
        {
            Assert.Equal(2, handler.Calls.Count);
            Assert.All(handler.Calls, call => Assert.Equal("/v3/smtp/email", call.Path));
            Assert.Equal(2, handler.Calls.Select(x => x.Content.GetProperty("to")[0].GetProperty("email").GetString()).Distinct().Count());
            return;
        }
        Assert.Equal(enableSms ? 2 : 1, handler.Calls.Count);
        var call = Assert.Single(handler.Calls, x => x.Path == "/v3/smtp/email");
        Assert.Equal("Lotus Grove Colombo", call.Content.GetProperty("sender").GetProperty("name").GetString());
        var html = call.Content.GetProperty("htmlContent").GetString()!;
        Assert.Contains("https://res.cloudinary.com/", html);
        Assert.Contains("Welcome, Test", html);
        Assert.Contains("Unsubscribe", html);
        Assert.DoesNotContain("<img", call.Content.GetProperty("textContent").GetString()!);
        Assert.Equal("guest@example.test", call.Content.GetProperty("to")[0].GetProperty("email").GetString());
        if (enableSms)
        {
            var sms = Assert.Single(handler.Calls, x => x.Path == "/v3/transactionalSMS/send");
            Assert.Equal("94771234567", sms.Content.GetProperty("recipient").GetString());
            Assert.Equal("transactional", sms.Content.GetProperty("type").GetString());
        }
        Assert.Equal(enableSms ? 2 : 3, await db.NotificationLogs.CountAsync(l => l.Kind == NotificationKind.Welcome &&
            l.State == NotificationState.Queued));
    }

    [Fact]
    public async Task Brevo_RespectsChannelConsentAndUnsubscribeAcrossRepeatedScans()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var seed = await SeedTenantAsync(factory, "Cafe", "cafe", "Table 1", true);
        var diner = factory.CreateClient();
        var birthday = DateTime.UtcNow.AddDays(7);
        var signUp = await diner.PostAsJsonAsync($"/api/public/scan/{seed.QrToken}/signup", new
        {
            name = "Test Guest", phone = "077 123 4567", email = "guest@example.test",
            birthday = new DateOnly(2000, birthday.Month, birthday.Day), marketingEmailOptIn = true, marketingSmsOptIn = false
        });
        signUp.EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var handler = new BrevoHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.brevo.com/v3/") };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["BREVO_ENABLED"] = "true", ["Notifications:DryRun"] = "false", ["Notifications:AllowedTestRecipients:0"] = "guest@example.test",
            ["Notifications:AllowedTestRecipients:1"] = "+94771234567", ["BREVO_API_KEY"] = "test-only", ["BREVO_SENDER_EMAIL"] = "hello@example.test",
            ["BREVO_SMS_SENDER"] = "Cafe", ["BACKEND_URL"] = "https://example.test"
        }).Build();
        var clock = new TestClock(DateTimeOffset.UtcNow);
        var sender = new BrevoSender(http, config);
        tenant.SetTenant(seed.TenantId);
        var restaurant = await db.Restaurants.SingleAsync();
        restaurant.ConfigureMessaging(restaurant.Messaging() with { QuietStart = 0, QuietEnd = 0, SendHour = 0 });
        await db.SaveChangesAsync();
        var service = new NotificationService(db, tenant, config, scope.ServiceProvider.GetRequiredService<IHostEnvironment>(),
            clock, new ConsentGate(), sender, sender);
        var job = new NotificationJobs(db, tenant, service,
            new BirthdayService(db, service, scope.ServiceProvider.GetRequiredService<IRewardCodeGenerator>()),
            new RewardReminderService(db, service), new RewardExpiryService(db));
        var issued = clock.Now;
        await job.RunTenant(seed.TenantId, default);
        await job.RunTenant(seed.TenantId, default);
        Assert.Single(await db.CustomerRewards.Where(r => r.RewardType == RewardType.Birthday).ToListAsync());
        Assert.Equal(2, handler.Calls.Count);
        Assert.All(handler.Calls, call => Assert.Equal("/v3/smtp/email", call.Path));
        var welcome = await db.NotificationLogs.SingleAsync(n => n.Channel == ConsentType.MarketingEmail && n.Kind == NotificationKind.Welcome);
        Assert.NotNull(welcome.ProviderMessageId);
        var link = "/api/public/notifications/unsubscribe/" + welcome.UnsubscribeToken;
        (await diner.GetAsync(link)).EnsureSuccessStatusCode();
        (await diner.PostAsync(link, null)).EnsureSuccessStatusCode();
        await db.CustomerConsents.AddAsync(new CustomerConsent(seed.TenantId, welcome.CustomerId!.Value, ConsentType.MarketingSms,
            true, DateTime.UtcNow, "v1", "SMS offers", "test", null));
        await db.SaveChangesAsync();
        clock.Now = issued.AddDays(7);
        await job.RunTenant(seed.TenantId, default);
        await job.RunTenant(seed.TenantId, default);
        Assert.Equal(4, handler.Calls.Count);
        var sms = handler.Calls.Last();
        Assert.Equal("/v3/transactionalSMS/send", sms.Path);
        Assert.Equal("94771234567", sms.Content.GetProperty("recipient").GetString());
        Assert.Contains("STOP", sms.Content.GetProperty("content").GetString());
        Assert.Equal("marketing", sms.Content.GetProperty("type").GetString());
        handler.Status = HttpStatusCode.GatewayTimeout;
        var uncertain = await service.Locked(() => service.Queue(welcome.CustomerId, null, NotificationKind.Welcome,
            ConsentType.MarketingSms, "uncertain", service.Now, default), default);
        var direct = new DirectMessage("+94771234567", "sample", true, true);
        Assert.Equal("Unknown", (await service.Dispatch(uncertain, default, direct)).Status);
        await job.Deliver(seed.TenantId, uncertain, default);
        Assert.Equal(5, handler.Calls.Count);
        var hook = "/api/webhooks/brevo";
        var data = new { messageId = 126, msg_status = "hard_bounce" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await diner.PostAsJsonAsync(hook, data)).StatusCode);
        diner.DefaultRequestHeaders.Authorization = new("Bearer","webhook-test-only");
        for (int i=0;i<2;i++) Assert.Equal(HttpStatusCode.NoContent,(await diner.PostAsJsonAsync(hook,data)).StatusCode);
        Assert.Single(await db.CustomerConsents.AsNoTracking().Where(c=>c.Source=="Webhook" && !c.Granted && c.ConsentType==ConsentType.MarketingSms).ToListAsync());
        Assert.Equal(NotificationState.Bounced, (await db.NotificationLogs.AsNoTracking().SingleAsync(l=>l.ProviderMessageId=="126")).State);
        handler.Status = HttpStatusCode.TooManyRequests;
        var result = await sender.SendSms(new Delivery("+94771234567",
            new Rendered("", "Test", "", "GSM-7", 1, null), null), default);
        Assert.Equal(NotificationState.RateLimited, result.State);
    }

    [Fact]
    public async Task DryRunIsTenantScopedAndSkipsFeedbackAlreadyReceived()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var a = await SeedTenantAsync(factory, "A Cafe", "a-cafe", "A", true);
        var b = await SeedTenantAsync(factory, "B Cafe", "b-cafe", "B", true);
        var diner = factory.CreateClient();
        diner.DefaultRequestHeaders.Add("X-Visit-Session", Guid.NewGuid().ToString());
        var path = $"/api/public/scan/{a.QrToken}";
        var signup = new { name="Test Guest",phone="077 123 4567",email="guest@example.test",
            birthday="1995-04-12",marketingEmailOptIn=true,marketingSmsOptIn=false };
        (await diner.PostAsJsonAsync(path+"/signup",signup)).EnsureSuccessStatusCode();
        var receipt = await Place(diner,a);
        var tracking = "/api/public/orders/"+receipt.TrackingToken;
        var order = await diner.GetFromJsonAsync<RestaurantAI.Application.Features.Orders.OrderView>(tracking);
        var staff = factory.CreateClient();
        staff.DefaultRequestHeaders.Authorization = new("Bearer",a.OwnerJwt);
        var settings = await staff.GetFromJsonAsync<SettingsView>("/api/notifications/settings");
        Assert.True(settings!.DryRun);
        (await staff.PutAsJsonAsync("/api/notifications/settings",settings.Settings with { QuietStart=0,QuietEnd=0 })).EnsureSuccessStatusCode();
        var templates = await staff.GetFromJsonAsync<List<TemplateDto>>("/api/notification-templates");
        Assert.Equal(14,templates!.Count);
        Assert.Equal(2,templates.Count(t => t.Type == "PointsEarned"));
        Assert.Equal(2,templates.Count(t => t.Type == "ReferralInvitation"));
        var template=templates.First() with { Body="Updated {{restaurantName}}" };
        (await staff.PutAsJsonAsync("/api/notification-templates",template)).EnsureSuccessStatusCode();
        (await staff.PostAsJsonAsync("/api/notification-templates/preview",template)).EnsureSuccessStatusCode();
        foreach(var status in new[]{"Accepted","Preparing","Ready","Served","Completed"})
            (await staff.PatchAsJsonAsync($"/api/orders/{order!.Id}/status",new {status})).EnsureSuccessStatusCode();
        (await diner.PostAsJsonAsync(tracking+"/feedback",new {rating=3})).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(a.TenantId);
        var review=await db.Notifications.Where(n=>n.Kind==NotificationKind.ReviewInvitation).ToListAsync();
        Assert.Equal(2,review.Count);
        Assert.All(review,n=>{Assert.NotNull(n.CustomerId); Assert.True(n.ScheduledUtc>DateTime.UtcNow.AddMinutes(25));n.Reschedule(DateTime.UtcNow);});
        await db.SaveChangesAsync();
        using(var other=factory.Services.CreateScope())
            await other.ServiceProvider.GetRequiredService<NotificationJobs>().RunTenant(b.TenantId,default);
        Assert.All(await db.NotificationLogs.AsNoTracking().ToListAsync(),l=>Assert.Equal(NotificationState.Queued,l.State));
        await scope.ServiceProvider.GetRequiredService<NotificationJobs>().RunTenant(a.TenantId,default);
        var logs=await staff.GetFromJsonAsync<List<MessageRow>>("/api/notifications");
        Assert.Single(logs!.Where(l=>l.Type=="WelcomeReward" && l.Status=="DryRun" && l.Recipient=="g***"));
        Assert.Equal(2,logs!.Count(l=>l.Reason=="already_reviewed"));
        Assert.Equal(0,(await staff.GetFromJsonAsync<Usage>("/api/notifications/usage"))!.Email);
        (await staff.PutAsJsonAsync("/api/notifications/settings",settings.Settings with {RequirePhoneVerification=true})).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest,(await diner.PostAsJsonAsync(path+"/signup",signup)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await diner.PostAsJsonAsync(path+"/otp",new {signup.phone,consent=true})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await diner.PostAsJsonAsync(path+"/otp",new {signup.phone,consent=true})).StatusCode);
        Assert.Single(await db.PhoneChallenges.ToListAsync());
    }

    [Fact]
    public async Task OtpRequiresDeliveryAndCannotBeReplayed()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var seed = await SeedTenantAsync(factory, "Cafe", "code-cafe", "A", true);
        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var tenant = sp.GetRequiredService<ITenantContext>();
        tenant.SetTenant(seed.TenantId);
        var r = await db.Restaurants.SingleAsync();
        r.ConfigureMessaging(r.Messaging() with { RequirePhoneVerification = true });
        await db.SaveChangesAsync();
        var handler = new BrevoHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/v3/") };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["BREVO_ENABLED"]="true", ["Notifications:DryRun"]="false",
            ["NOTIFICATIONS_ALLOWED_RECIPIENTS"]="+94771234567", ["BREVO_API_KEY"]="fake",
            ["BREVO_SMS_SENDER"]="Cafe"
        }).Build();
        var sender = new BrevoSender(http,config);
        var service = new NotificationService(db,tenant,config,sp.GetRequiredService<IHostEnvironment>(),
            TimeProvider.System,new ConsentGate(),sender,sender);
        var verification = new PhoneVerification(sp.GetRequiredService<IQrTenantResolver>(),tenant,db,service,
            sp.GetRequiredService<IPhoneNumberNormalizer>());
        await verification.Request(seed.QrToken,"+94771234567",true,default);
        var body = handler.Calls.Single().Content.GetProperty("content").GetString()!;
        Assert.DoesNotContain("STOP",body);
        Assert.Equal(1,(await service.UsageAsync(r,default)).Sms);
        Assert.Empty(await db.CustomerRewards.ToListAsync());
        var verificationCode = System.Text.RegularExpressions.Regex.Match(body,@"[0-9]{6}").Value;
        var payload = new {name="Test Guest",phone="+94771234567",email="guest@example.test",birthday="1995-04-12",verificationCode};
        var diner = factory.CreateClient();
        var path = $"/api/public/scan/{seed.QrToken}/signup";
        (await diner.PostAsJsonAsync(path,payload)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest,(await diner.PostAsJsonAsync(path,payload)).StatusCode);
        Assert.Single(await db.CustomerRewards.ToListAsync());
    }
}
