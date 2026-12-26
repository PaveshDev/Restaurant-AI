using System.Text;
using Hangfire;
using Hangfire.PostgreSql;
using RestaurantAI.Infrastructure.Messaging.Brevo;
using RestaurantAI.Application.Features.Notifications;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Infrastructure.AI;
using RestaurantAI.Infrastructure.Identity;
using RestaurantAI.Infrastructure.Persistence.Context;
using RestaurantAI.Infrastructure.QRCode;
using RestaurantAI.Infrastructure.Repositories;

namespace RestaurantAI.Infrastructure.Services;

/// <summary>
/// Registers Infrastructure implementations: Persistence, Identity, JWT Auth, QR, Rewards, and lifecycle messaging.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<ITenantContext, TenantContext>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IIdentityRepository, IdentityRepository>();

        services.AddScoped<IQrTenantResolver, QrTenantResolver>();
        services.AddScoped<ITableRepository, TableRepository>();
        services.AddScoped<IMenuRepository, MenuRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IRewardRepository, RewardRepository>();
        services.AddScoped<IAiConversationRepository, AiConversationRepository>();
        services.AddScoped<IRestaurantKnowledgeRepository, RestaurantKnowledgeRepository>();
        services.AddScoped<IAiUsageLogRepository, AiUsageLogRepository>();

        services.AddMemoryCache();
        services.AddScoped<IMenuKnowledgeProvider, MemoryCachedMenuKnowledgeProvider>();
        services.AddScoped<IMenuRetriever, DefaultMenuRetriever>();

        var aiServiceUrl = configuration["AI_SERVICE_URL"]
                           ?? configuration["AiService:Url"]
                           ?? "http://localhost:8000";

        services.AddHttpClient<IAiAssistantClient, AiAssistantHttpClient>(client =>
        {
            client.BaseAddress = new Uri(aiServiceUrl.Trim().TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        services.AddSingleton<IQrTokenGenerator, QrTokenGenerator>();
        services.AddSingleton<IQrCodeGenerator, QrCodeGenerator>();
        services.AddSingleton<IFrontendUrlProvider, FrontendUrlProvider>();
        services.AddSingleton<IRewardCodeGenerator, RewardCodeGenerator>();
        services.AddSingleton<IPhoneNumberNormalizer, LibPhoneNumberNormalizer>();
        services.AddScoped<INotificationScheduler, LifecycleScheduler>();
        services.AddScoped<NotificationPreferences>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<NotificationJobs>();
        services.AddScoped<MessagingAdmin>();
        services.AddScoped<NotificationService>();
        services.AddScoped<BirthdayService>();
        services.AddScoped<RewardReminderService>();
        services.AddScoped<RewardExpiryService>();
        services.AddScoped<IPhoneVerification, PhoneVerification>();
        services.AddSingleton(new RestaurantAI.Application.Features.Authentication.MessagingDefaults(configuration["Notifications:DefaultTimeZone"] ?? "UTC"));
        services.AddScoped<INotificationPolicy, ConsentGate>();
        services.AddScoped<ISmsSender>(sp => sp.GetRequiredService<BrevoSender>());
        services.AddScoped<IEmailSender>(sp => sp.GetRequiredService<BrevoSender>());
        services.AddHttpClient<BrevoSender>(client =>
        {
            client.BaseAddress = new Uri("https://api.brevo.com/v3/");
            client.Timeout = TimeSpan.FromSeconds(15);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
          .RedactLoggedHeaders(new[] { "api-key" });

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            connectionString = configuration["DATABASE_URL"];

        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));
        }

        if (configuration.GetValue<bool>("BREVO_ENABLED"))
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("Brevo jobs require a configured PostgreSQL database.");
            if (!configuration.GetValue("Notifications:DryRun", true))
            {
                var sandbox = configuration.GetValue<bool>("Notifications:SandboxWelcomeOnly");
                if (sandbox && (new Npgsql.NpgsqlConnectionStringBuilder(connectionString).Database != "restaurantai_sandbox" ||
                    string.IsNullOrWhiteSpace(configuration["Notifications:SandboxRestaurant"]) ||
                    !System.Net.Mail.MailAddress.TryCreate(configuration["NOTIFICATIONS_ALLOWED_RECIPIENTS"], out _)))
                    throw new InvalidOperationException("Sandbox welcome email requires a sandbox database, restaurant and test address.");
                var phone = configuration["Notifications:SandboxPhone"];
                if (sandbox && !string.IsNullOrWhiteSpace(phone) &&
                    (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"\A\+[1-9][0-9]{7,14}\z") ||
                     !RestaurantAI.Domain.Entities.Restaurant.ValidSender(configuration["BREVO_SMS_SENDER"] ?? "")))
                    throw new InvalidOperationException("Sandbox SMS requires one E.164 phone number and a valid sender.");
                var required = new[] { "BREVO_API_KEY", "BREVO_WEBHOOK_SECRET", "BREVO_SENDER_EMAIL", "BACKEND_URL" };
                var smsEnabled = configuration.GetValue("BREVO_SMS_ENABLED", true);
                foreach (var variable in sandbox || !smsEnabled ? required : required.Append("BREVO_SMS_SENDER"))
                    if (string.IsNullOrWhiteSpace(configuration[variable])) throw new InvalidOperationException($"Missing {variable}");
                if (!Uri.TryCreate(configuration["BACKEND_URL"], UriKind.Absolute, out var uri) ||
                    !(sandbox && uri.IsLoopback && uri.Scheme == "http") && (uri.IsLoopback || uri.Scheme != "https"))
                    throw new InvalidOperationException("Set a public HTTPS BACKEND_URL.");
            }
            var polling = Math.Clamp(configuration.GetValue("Hangfire:PollSeconds", 60), 15, 300);
            services.AddHangfire(h => h.UsePostgreSqlStorage(options => options.UseNpgsqlConnection(connectionString),
                new PostgreSqlStorageOptions
                {
                    SchemaName = "restaurant_jobs",
                    QueuePollInterval = TimeSpan.FromSeconds(polling),
                    InvisibilityTimeout = TimeSpan.FromMinutes(Math.Max(5, configuration.GetValue("Hangfire:InvisibilityMinutes", 30)))
                }));
            services.AddHangfireServer(options =>
            {
                options.WorkerCount = 2;
                options.SchedulePollingInterval = TimeSpan.FromSeconds(polling);
            });
        }

        services.AddScoped<IApplicationDbContext>(sp =>
            sp.GetRequiredService<ApplicationDbContext>());

        var jwtSecret = configuration["JWT_SECRET"] ?? configuration["Jwt:Secret"];
        if (!string.IsNullOrWhiteSpace(jwtSecret))
        {
            var issuer = configuration["Jwt:Issuer"] ?? "RestaurantAI";
            var audience = configuration["Jwt:Audience"] ?? "RestaurantAI.Clients";

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.Events = new JwtBearerEvents
                    {
                        OnMessageReceived = context =>
                        {
                            if (context.Request.Path == "/hubs/orders" && context.HttpContext.WebSockets.IsWebSocketRequest)
                                context.Token = context.Request.Query["access_token"];
                            return Task.CompletedTask;
                        }
                    };
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = issuer,
                        ValidAudience = audience,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
                    };
                });
        }

        return services;
    }
}
