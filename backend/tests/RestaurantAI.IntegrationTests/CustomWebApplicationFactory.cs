using Hangfire;
using Hangfire.InMemory;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.IntegrationTests;

public sealed class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly int _signupIpLimitPerMinute;
    private readonly int _signupTokenLimitPerMinute;
    private readonly int _chatIpLimitPerMinute;
    private readonly int _chatTokenLimitPerMinute;

    public CustomWebApplicationFactory(
        int signupIpLimitPerMinute = 100,
        int signupTokenLimitPerMinute = 100,
        int chatIpLimitPerMinute = 100,
        int chatTokenLimitPerMinute = 100)
    {
        _signupIpLimitPerMinute = signupIpLimitPerMinute;
        _signupTokenLimitPerMinute = signupTokenLimitPerMinute;
        _chatIpLimitPerMinute = chatIpLimitPerMinute;
        _chatTokenLimitPerMinute = chatTokenLimitPerMinute;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("BREVO_ENABLED", "false");
        builder.UseSetting("BREVO_WEBHOOK_SECRET", "webhook-test-only");
        builder.UseSetting("Notifications:DryRun", "true");
        builder.UseSetting("JWT_SECRET", "integration-test-jwt-secret-key-at-least-32-chars");
        builder.UseSetting("FRONTEND_URL", "http://localhost:5173");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = string.Empty,
                ["DATABASE_URL"] = string.Empty,
                ["Jwt:Secret"] = "integration-test-jwt-secret-key-at-least-32-chars",
                ["Jwt:Issuer"] = "RestaurantAI",
                ["Jwt:Audience"] = "RestaurantAI.Clients",
                ["FRONTEND_URL"] = "http://localhost:5173",
                ["RateLimiting:SignupIpLimitPerMinute"] = _signupIpLimitPerMinute.ToString(),
                ["RateLimiting:SignupTokenLimitPerMinute"] = _signupTokenLimitPerMinute.ToString(),
                ["RateLimiting:ChatIpLimitPerMinute"] = _chatIpLimitPerMinute.ToString(),
                ["RateLimiting:ChatTokenLimitPerMinute"] = _chatTokenLimitPerMinute.ToString()
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<ApplicationDbContext>();
            services.RemoveAll<IAiAssistantClient>();

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite(_connection));

            services.AddSingleton<IAiAssistantClient, TestAiAssistantClient>();
            services.AddHangfire(h => h.UseInMemoryStorage());
        });
    }

    private sealed class TestAiAssistantClient : IAiAssistantClient
    {
        public Task<AiAssistantChatResponse> SendMenuChatAsync(
            AiAssistantChatRequest request,
            CancellationToken cancellationToken = default)
        {
            var chicken = request.MenuItems
                .Where(i => i.IsAvailable && i.Name.Contains("Dish", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var ids = chicken.Select(i => i.Id).ToList();
            var names = string.Join(", ", chicken.Select(i => i.Name));
            var reply = ids.Count > 0
                ? $"For {request.RestaurantName}, we have: {names}."
                : "I'm not sure, please ask your server.";

            return Task.FromResult(new AiAssistantChatResponse(
                reply,
                ids,
                chicken.Any(i => !i.AllergenInfoVerified),
                "gemini-test-double",
                50,
                20,
                15,
                true));
        }
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.EnsureCreatedAsync();
    }

    public new async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
        await base.DisposeAsync();
    }
}
