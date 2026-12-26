using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAI.Infrastructure.Persistence.Context;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using RestaurantAI.Application.Features.Menu;
using RestaurantAI.Application.Features.Orders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.IntegrationTests;

public sealed partial class PublicScanAndIsolationIntegrationTests
{
    private static async Task<OrderReceipt> Place(HttpClient client, SeededTenant seed)
    {
        var path = $"/api/public/scan/{seed.QrToken}";
        var menu = await client.GetFromJsonAsync<PublicMenuDto>(path + "/menu");
        var id = menu!.Categories.Single().Items.Single().Id;
        var body = new { items = new[] { new { menuItemId = id, quantity = 2, notes = "Nut allergy", price = 0, name = "Fake" } }, total = 0 };
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var response = await client.PostAsJsonAsync(path + "/orders", body);
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<OrderReceipt>();
        var retry = await client.PostAsJsonAsync(path + "/orders", body);
        Assert.Equal(receipt, await retry.Content.ReadFromJsonAsync<OrderReceipt>());
        client.DefaultRequestHeaders.Remove("Idempotency-Key");
        return receipt!;
    }

    [Fact]
    public async Task OrderingEnforcesPricesIsolationAndReviewAccess()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var a = await SeedTenantAsync(factory, "A Bistro", "a-bistro", "Table A", true);
        var b = await SeedTenantAsync(factory, "B Bistro", "b-bistro", "Table B", true);
        var diner = factory.CreateClient();
        var first = await Place(diner, a);
        var second = await Place(diner, b);
        var path = "/api/public/orders/" + first.TrackingToken;
        var order = (await diner.GetFromJsonAsync<OrderView>(path))!;
        Assert.Equal(29m, order.Total);
        Assert.True(order.AllergyNote);
        Assert.Equal("A Bistro Dish", order.Items.Single().Name);
        Assert.NotEqual(order.Id, (await diner.GetFromJsonAsync<OrderView>("/api/public/orders/" + second.TrackingToken))!.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await diner.GetAsync("/api/public/orders/bad")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await diner.PostAsJsonAsync("/api/public/scan/bad/orders", new { items = Array.Empty<object>() })).StatusCode);
        var staff = factory.CreateClient();
        staff.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", b.OwnerJwt);
        var url = $"/api/orders/{order.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await staff.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await staff.PatchAsJsonAsync(url + "/status", new { status = "Accepted" })).StatusCode);
        staff.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", a.OwnerJwt);
        foreach (var status in new[] { "Accepted", "Preparing", "Ready", "Served" })
            (await staff.PatchAsJsonAsync(url + "/status", new { status })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await diner.PostAsync(path + "/cancel", null)).StatusCode);
        (await diner.PostAsJsonAsync(path + "/feedback", new { rating = 1 })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await diner.PostAsJsonAsync(path + "/feedback", new { rating = 5 })).StatusCode);
        Assert.NotNull((await diner.GetFromJsonAsync<ReviewLink>(path + "/review-invitation"))!.Url);
        (await diner.PostAsync(path + "/review-invitation/click", null)).EnsureSuccessStatusCode();
        Assert.Single((await staff.GetFromJsonAsync<List<FeedbackView>>("/api/feedback?rating=1"))!);
        Assert.Single((await staff.GetFromJsonAsync<List<OrderView>>("/api/orders"))!);
        await diner.PostAsJsonAsync("/api/public/scan/bad/orders", new { items = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.TooManyRequests, (await diner.PostAsJsonAsync("/api/public/scan/bad/orders", new { items = Array.Empty<object>() })).StatusCode);
    }

    [Fact]
    public async Task VisitCookieRequiresMatchingSessionAndTable()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var table = await SeedTenantAsync(factory, "Visit", "visit", "Table A", true);
        var diner = factory.CreateClient();
        diner.DefaultRequestHeaders.Add("X-Visit-Session", Guid.NewGuid().ToString());
        var signup = await diner.PostAsJsonAsync($"/api/public/scan/{table.QrToken}/signup", new
        {
            name = "Test Diner", phone = "077 123 4567", email = "guest@example.test", birthday = "1995-04-12"
        });
        signup.EnsureSuccessStatusCode();
        var linked = await Place(diner, table);
        diner.DefaultRequestHeaders.Remove("X-Visit-Session");
        var anonymous = await Place(diner, table);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rows = await db.Orders.IgnoreQueryFilters().ToListAsync();
        Assert.NotNull(rows.Single(o => o.TrackingToken == linked.TrackingToken).CustomerId);
        Assert.Null(rows.Single(o => o.TrackingToken == anonymous.TrackingToken).CustomerId);
    }

    [Fact]
    public async Task RechecksSoldOutAndScheduledItemsAtCheckout()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var seed = await SeedTenantAsync(factory, "Windows", "windows", "A", true);
        var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var dishes = await db.MenuItems.IgnoreQueryFilters().Where(i => i.TenantId == seed.TenantId).ToListAsync();
        var visible = dishes.Single(i => i.IsAvailable);
        db.MenuAvailabilities.Add(new MenuAvailability(seed.TenantId, visible.Id, DateTime.UtcNow.AddDays(3).DayOfWeek,
            new TimeOnly(8, 0), new TimeOnly(12, 0)));
        await db.SaveChangesAsync();
        foreach (var dish in dishes)
        {
            var res = await client.PostAsJsonAsync($"/api/public/scan/{seed.QrToken}/orders",
                new { items = new[] { new { menuItemId = dish.Id, quantity = 1 } } });
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        }
        Assert.Empty(await db.Orders.IgnoreQueryFilters().ToListAsync());
    }

    private static async Task<string> ReadFrame(WebSocket socket)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var buffer = new byte[8192];
        var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
        return Encoding.UTF8.GetString(buffer, 0, result.Count);
    }

    private static async Task SendFrame(WebSocket socket, string json) =>
        await socket.SendAsync(Encoding.UTF8.GetBytes(json + "\u001e"), WebSocketMessageType.Text, true, CancellationToken.None);

    [Fact]
    public async Task HubDeliversOnlyOwnTenantAndTrackedOrder()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var a = await SeedTenantAsync(factory, "Alpha", "alpha", "A", true);
        var b = await SeedTenantAsync(factory, "Beta", "beta", "B", true);
        var diner = factory.CreateClient();
        var ws = factory.Server.CreateWebSocketClient();
        using var staff = await ws.ConnectAsync(new Uri("ws://localhost/hubs/orders?access_token=" + a.OwnerJwt), default);
        const string hello = """{"protocol":"json","version":1}""";
        await SendFrame(staff, hello);
        Assert.Contains("{}", await ReadFrame(staff));
        var other = await Place(diner, b);
        var own = await Place(diner, a);
        var path = "/api/public/orders/" + own.TrackingToken;
        var order = (await diner.GetFromJsonAsync<OrderView>(path))!;
        var message = await ReadFrame(staff);
        Assert.Contains("NewOrderPlaced", message);
        Assert.Contains(order.Id.ToString(), message);
        using var customer = await ws.ConnectAsync(new Uri("ws://localhost/hubs/orders"), default);
        await SendFrame(customer, hello);
        await ReadFrame(customer);
        await SendFrame(customer, System.Text.Json.JsonSerializer.Serialize(new
            { type = 1, invocationId = "1", target = "Track", arguments = new[] { own.TrackingToken } }));
        Assert.DoesNotContain("error", await ReadFrame(customer));
        (await diner.PostAsync("/api/public/orders/" + other.TrackingToken + "/cancel", null)).EnsureSuccessStatusCode();
        (await diner.PostAsync(path + "/cancel", null)).EnsureSuccessStatusCode();
        var update = await ReadFrame(customer);
        Assert.Contains("OrderStatusChanged", update);
        Assert.Contains(order.Id.ToString(), update);
        Assert.Contains(order.Id.ToString(), await ReadFrame(staff));
        customer.Abort();
        staff.Abort();
    }
}
