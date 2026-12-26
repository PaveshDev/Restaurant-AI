using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantAI.Application.Features.Orders;
using RestaurantAI.API.Hubs;
using RestaurantAI.Infrastructure.Repositories;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi.Models;
using RestaurantAI.Application.Common;
using RestaurantAI.Infrastructure.Services;

namespace RestaurantAI.API.Extensions;

/// <summary>
/// Composition root wiring Application, Infrastructure, SignalR, Rate Limiting, CORS, Swagger, and API services.
/// </summary>
public static class ServiceCollectionExtensions
{
    public const string PublicSignupRateLimitPolicy = "PublicSignupLimiter";

    public static IServiceCollection AddRestaurantAiServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddApplication();
        services.AddInfrastructure(configuration);
        services.AddSignalR();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderNotifier, OrderNotifier>();
        services.AddScoped<OrderService>();
        services.AddScoped<KitchenOrderService>();
        services.AddScoped<FeedbackService>();

        var frontendUrl = (configuration["FRONTEND_URL"]
                           ?? configuration["Cors:FrontendUrl"]
                           ?? "http://localhost:5173")
                          .Trim()
                          .TrimEnd('/');

        services.AddCors(options =>
        {
            options.AddPolicy("FrontendPolicy", policy =>
                policy.WithOrigins(frontendUrl)
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials());
        });

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            foreach (var address in (configuration["TRUSTED_PROXY_IPS"] ?? "").Split(',',
                         StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                options.KnownProxies.Add(System.Net.IPAddress.Parse(address));
        });

        services.AddRateLimiter(options =>
        {
            options.AddPolicy("member-search", context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ??
                context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
            options.AddPolicy("checkout", context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ??
                context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 90, Window = TimeSpan.FromMinutes(1) }));
            options.AddPolicy("loyalty", context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst("tenant_id")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
            options.AddFixedWindowLimiter("webhooks", o =>
            {
                o.PermitLimit = 300;
                o.Window = TimeSpan.FromMinutes(1);
            });
            options.AddPolicy("staff-send", context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst("tenant_id")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 4, Window = TimeSpan.FromMinutes(1) }));
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            var signupIpLimit = int.TryParse(configuration["RateLimiting:SignupIpLimitPerMinute"], out var ipLim) && ipLim > 0
                ? ipLim
                : 15;
            var signupTokenLimit = int.TryParse(configuration["RateLimiting:SignupTokenLimitPerMinute"], out var tokLim) && tokLim > 0
                ? tokLim
                : 30;
            var chatIpLimit = int.TryParse(configuration["RateLimiting:ChatIpLimitPerMinute"], out var cIpLim) && cIpLim > 0
                ? cIpLim
                : 10;
            var chatTokenLimit = int.TryParse(configuration["RateLimiting:ChatTokenLimitPerMinute"], out var cTokLim) && cTokLim > 0
                ? cTokLim
                : 20;

            var signupIpLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (!IsPublicScanPost(context, "/signup") && !IsPublicScanPost(context, "/otp"))
                    return RateLimitPartition.GetNoLimiter("none");

                var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(
                    $"signup:ip:{ip}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = signupIpLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

            var signupTokenLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (!IsPublicScanPost(context, "/signup") && !IsPublicScanPost(context, "/otp"))
                    return RateLimitPartition.GetNoLimiter("none");

                var token = ExtractScanToken(context) ?? "missing";
                return RateLimitPartition.GetFixedWindowLimiter(
                    $"signup:token:{token}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = signupTokenLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

            var chatIpLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (!IsPublicScanPost(context, "/chat"))
                    return RateLimitPartition.GetNoLimiter("none");

                var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(
                    $"chat:ip:{ip}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = chatIpLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

            var chatTokenLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (!IsPublicScanPost(context, "/chat"))
                    return RateLimitPartition.GetNoLimiter("none");

                var token = ExtractScanToken(context) ?? "missing";
                return RateLimitPartition.GetFixedWindowLimiter(
                    $"chat:token:{token}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = chatTokenLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

            static PartitionedRateLimiter<HttpContext> OrderLimiter(bool byIp) =>
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                {
                    var placement = IsPublicScanPost(context, "/orders");
                    if (!placement && !context.Request.Path.StartsWithSegments("/api/public/orders"))
                        return RateLimitPartition.GetNoLimiter("none");
                    var key = byIp ? context.Connection.RemoteIpAddress?.ToString()
                        : placement ? ExtractScanToken(context) : context.Request.RouteValues["trackingToken"]?.ToString();
                    return RateLimitPartition.GetFixedWindowLimiter($"order:{placement}:{key}", _ =>
                        new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = placement ? (byIp ? 6 : 8) : (byIp ? 240 : 60),
                            Window = TimeSpan.FromMinutes(1)
                        });
                });

            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                OrderLimiter(true), OrderLimiter(false),
                signupIpLimiter,
                signupTokenLimiter,
                chatIpLimiter,
                chatTokenLimiter);
        });

        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "RestaurantAI API",
                Version = "v1",
                Description = "Multi-tenant SaaS API for QR table entry, pre-menu deal capture, digital menu management, and retention automation."
            });

            var bearerScheme = new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Enter JWT Bearer token"
            };

            c.AddSecurityDefinition("Bearer", bearerScheme);
            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                    },
                    Array.Empty<string>()
                }
            });
        });

        return services;
    }

    private static bool IsPublicScanPost(HttpContext context, string suffix) =>
        HttpMethods.IsPost(context.Request.Method) &&
        context.Request.Path.Value is string path &&
        path.StartsWith("/api/public/scan/", StringComparison.OrdinalIgnoreCase) &&
        path.TrimEnd('/').EndsWith(suffix, StringComparison.OrdinalIgnoreCase);

    private static string? ExtractScanToken(HttpContext context)
    {
        if (context.Request.RouteValues.TryGetValue("qrToken", out var val) && val is string s && !string.IsNullOrWhiteSpace(s))
            return s;

        var path = context.Request.Path.Value;
        if (string.IsNullOrEmpty(path))
            return null;

        const string prefix = "/api/public/scan/";
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return null;

        var remainder = path[prefix.Length..];
        var slashIndex = remainder.IndexOf('/');
        return slashIndex > 0 ? remainder[..slashIndex] : null;
    }
}
