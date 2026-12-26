using Hangfire;
using RestaurantAI.Infrastructure.Messaging.Brevo;
using RestaurantAI.API.Extensions;
using RestaurantAI.API.Hubs;
using RestaurantAI.API.Middleware;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Infrastructure.Persistence.Context;
using RestaurantAI.Infrastructure.Persistence.Seed;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
    ProjectEnvironment.Load(builder.Configuration, builder.Environment.ContentRootPath);
// Request-start logs can contain tracking links or WebSocket access tokens.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);

builder.Services.AddScoped<RestaurantAI.Infrastructure.Services.DatabaseReadiness>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient("menu-photos", client => client.Timeout = TimeSpan.FromSeconds(80))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped(sp =>
{
    var context = sp.GetRequiredService<IHttpContextAccessor>().HttpContext!;
    Guid.TryParse(context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var actor);
    return new RestaurantAI.Infrastructure.Services.RequestIdentity(actor, context.Connection.RemoteIpAddress?.ToString(), context.RequestAborted);
});
builder.Services.AddScoped<RestaurantAI.Infrastructure.Services.LoyaltyService>();
builder.Services.AddScoped<RestaurantAI.Infrastructure.Services.DiningService>();
builder.Services.AddScoped<RestaurantAI.Infrastructure.Services.InsightsService>();
builder.Services.AddScoped<RestaurantAI.Infrastructure.Services.StaffService>();
builder.Services.AddScoped<RestaurantAI.Infrastructure.Services.PlatformService>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddRestaurantAiServices(builder.Configuration);

var app = builder.Build();

if (app.Configuration.GetValue<bool>("MIGRATE_ON_STARTUP"))
{
    using var scope = app.Services.CreateScope();
    var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.MigrateAsync(database.Database);
    await DatabaseSeeder.SeedPlansAsync(database);
}

if (args.Contains("--prepare-sandbox") || args.Contains("--create-superadmin"))
{
    using var commandScope = app.Services.CreateScope();
    var db = commandScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    if (args.Contains("--prepare-sandbox"))
    {
        var connection = new Npgsql.NpgsqlConnectionStringBuilder(Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetConnectionString(db.Database));
        if (!app.Environment.IsDevelopment() || connection.Host != "localhost" || connection.Database != "restaurantai_sandbox")
            throw new InvalidOperationException("Only the localhost restaurantai_sandbox database is supported.");
        await db.Database.EnsureCreatedAsync();
        await DatabaseSeeder.SeedPlansAsync(db);
        return;
    }
    var email = Environment.GetEnvironmentVariable("ADMIN_EMAIL");
    var password = Environment.GetEnvironmentVariable("ADMIN_PASSWORD");
    if (string.IsNullOrWhiteSpace(email) || password == null || password.Length < 16)
        throw new InvalidOperationException("Set ADMIN_EMAIL and a random ADMIN_PASSWORD of at least 16 characters.");
    var hash = commandScope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(password);
    var admin = new RestaurantAI.Domain.Entities.User(null,email,hash,"Platform","Admin",RestaurantAI.Domain.Enums.UserRole.SuperAdmin);
    db.Users.Add(admin);
    db.Add(new RestaurantAI.Domain.Entities.AdminAction {Actor=admin.Id,Target=admin.Id,Details="Local creation"});
    await db.SaveChangesAsync();
    return;
}

if (app.Configuration.GetValue<bool>("BREVO_ENABLED"))
{
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<TenantScanner>(
        "restaurant-notifications", job => job.Scan(CancellationToken.None), "*/10 * * * *");
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    await TrySeedDevelopmentDataAsync(app.Services);
}

app.UseForwardedHeaders();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseCors("FrontendPolicy");
var socketOptions = new WebSocketOptions();
socketOptions.AllowedOrigins.Add((builder.Configuration["FRONTEND_URL"] ??
    builder.Configuration["Cors:FrontendUrl"] ?? "http://localhost:5173").TrimEnd('/'));
app.UseWebSockets(socketOptions);
app.UseAuthentication();
app.UseRateLimiter();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();

if (app.Configuration.GetValue<bool>("BREVO_ENABLED") &&
    (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("HANGFIRE_DASHBOARD_ENABLED")))
{
    app.UseHangfireDashboard("/admin/hangfire", new DashboardOptions
    {
        Authorization = [new DashboardAccess(app.Environment.IsDevelopment())]
    });
}
app.MapControllers();
app.MapHub<OrderUpdatesHub>("/hubs/orders", options => options.CloseOnAuthenticationExpiration = true).RequireCors("FrontendPolicy");

app.Run();

static async Task TrySeedDevelopmentDataAsync(IServiceProvider services)
{
    try
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetService<ApplicationDbContext>();
        var qrTokenGenerator = scope.ServiceProvider.GetService<IQrTokenGenerator>();
        if (dbContext is null || qrTokenGenerator is null)
            return;

        if (!await dbContext.Database.CanConnectAsync())
            return;

        await DatabaseSeeder.SeedPlansAsync(dbContext);
        await DatabaseSeeder.SeedDevelopmentDemoMenuAsync(dbContext, qrTokenGenerator);
        await DatabaseSeeder.SeedDemoOrdersAsync(dbContext);
    }
    catch
    {
        // Database may not yet exist or have Part 2 migrations applied locally.
    }
}

public partial class Program { }
