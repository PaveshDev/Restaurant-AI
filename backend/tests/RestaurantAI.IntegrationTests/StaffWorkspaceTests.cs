using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RestaurantAI.Application.Features.Orders;

namespace RestaurantAI.IntegrationTests;

public sealed partial class PublicScanAndIsolationIntegrationTests
{
    [Fact]
    public async Task OwnerCreatesSeparateStaffWorkspacesAndHandsOffATicket()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var seed = await SeedTenantAsync(factory, "Garden", "garden", "Table 1", true);
        using var owner = factory.CreateClient();
        owner.DefaultRequestHeaders.Authorization = new("Bearer", seed.OwnerJwt);
        async Task<HttpClient> Account(string role)
        {
            var client = factory.CreateClient();
            var email = role.ToLowerInvariant() + "@example.test";
            var password = Guid.NewGuid().ToString("N");
            (await owner.PostAsJsonAsync("/api/staff", new { email, role, password })).EnsureSuccessStatusCode();
            var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
            login.EnsureSuccessStatusCode();
            var auth = await login.Content.ReadFromJsonAsync<JsonElement>();
            client.DefaultRequestHeaders.Authorization = new("Bearer", auth.GetProperty("accessToken").GetString());
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/staff")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/insights")).StatusCode);
            return client;
        }

        using var kitchen = await Account("Kitchen");
        using var waiter = await Account("RestaurantStaff");
        using var cashier = await Account("Cashier");
        using var guest = factory.CreateClient();
        var receipt = await Place(guest, seed);
        var order = await guest.GetFromJsonAsync<OrderView>("/api/public/orders/" + receipt.TrackingToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await kitchen.GetAsync("/api/orders?active=false")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await waiter.GetAsync("/api/orders?active=false")).StatusCode);
        (await kitchen.GetAsync("/api/orders")).EnsureSuccessStatusCode();
        (await cashier.GetAsync("/api/orders?active=false")).EnsureSuccessStatusCode();
        var statusUrl = $"/api/orders/{order!.Id}/status";
        (await waiter.GetAsync("/api/dining")).EnsureSuccessStatusCode();
        (await cashier.GetAsync("/api/dining/register")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await kitchen.GetAsync("/api/dining")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await waiter.GetAsync("/api/dining/register")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PostAsJsonAsync("/api/dining/assign", new {})).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PatchAsJsonAsync(statusUrl, new { status = "Accepted" })).StatusCode);
        foreach (var status in new[] { "Accepted", "Preparing", "Ready" })
            (await kitchen.PatchAsJsonAsync(statusUrl, new { status })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await kitchen.PatchAsJsonAsync(statusUrl, new { status = "Served" })).StatusCode);
        (await waiter.PatchAsJsonAsync(statusUrl, new { status = "Served" })).EnsureSuccessStatusCode();
        var team = await owner.GetFromJsonAsync<JsonElement>("/api/staff");
        var member = team.EnumerateArray().Single(x => x.GetProperty("role").GetString() == "Kitchen");
        (await owner.PatchAsJsonAsync("/api/staff/" + member.GetProperty("id").GetGuid(),
            new { email = "kitchen@example.test", role = "Cashier" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await kitchen.GetAsync("/api/orders")).StatusCode);
    }
}
