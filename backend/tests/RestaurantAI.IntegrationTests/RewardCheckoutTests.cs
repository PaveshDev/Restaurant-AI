using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAI.Application.Features.Menu;
using RestaurantAI.Application.Features.Orders;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.IntegrationTests;

public sealed partial class PublicScanAndIsolationIntegrationTests
{
    [Theory]
    [InlineData(RewardType.WelcomeOffer, 14.5)]
    [InlineData(RewardType.Birthday, 14.5)]
    [InlineData(RewardType.Loyalty, 14.5)]
    [InlineData(RewardType.Referral, 2.9)]
    public async Task RewardCheckout_QuotesBeforeRedeemingAndClosesOnlyOnce(RewardType type, decimal savings)
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var seed = await SeedTenantAsync(factory, "Lotus", "lotus", "Garden", true);
        using var cashier = factory.CreateClient();
        using var guest = factory.CreateClient();
        cashier.DefaultRequestHeaders.Authorization = new("Bearer", seed.OwnerJwt);
        const string phone = "0771234567";
        var scan = $"/api/public/scan/{seed.QrToken}";
        var signup = await guest.PostAsJsonAsync(scan + "/signup",
            new { name = "Member", phone, email = "member@example.test", birthday = "1995-04-12" });
        signup.EnsureSuccessStatusCode();
        async Task<JsonElement> Lookup()
        {
            var result = await cashier.PostAsJsonAsync("/api/loyalty/lookup", new { phone });
            result.EnsureSuccessStatusCode();
            return await result.Content.ReadFromJsonAsync<JsonElement>();
        }
        var member = await Lookup();
        var id = member.GetProperty("id").GetGuid();
        var welcome = member.GetProperty("rewards")[0];
        string title = welcome.GetProperty("title").GetString()!;
        string code = welcome.GetProperty("code").GetString()!;
        if (type == RewardType.Loyalty)
        {
            title = "Free Fresh Lime Juice";
            var item = await cashier.PutAsJsonAsync("/api/loyalty/catalogue",
                new { name = title, cost = 200, days = 30, active = true });
            var exchange = $"/api/loyalty/customers/{id}/exchange/{await item.Content.ReadFromJsonAsync<Guid>()}";
            Assert.False((await cashier.PostAsJsonAsync(exchange, new {})).IsSuccessStatusCode);
            (await cashier.PostAsJsonAsync($"/api/loyalty/customers/{id}/adjust",
                new { points = 200, reason = "Earned in test" })).EnsureSuccessStatusCode();
            var voucher = await cashier.PostAsJsonAsync(exchange, new {});
            voucher.EnsureSuccessStatusCode();
            code = (await voucher.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
            Assert.Equal(0, (await Lookup()).GetProperty("balance").GetInt32());
        }
        else if (type != RewardType.WelcomeOffer)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            scope.ServiceProvider.GetRequiredService<RestaurantAI.Application.Interfaces.ITenantContext>().SetTenant(seed.TenantId);
            title = type == RewardType.Birthday ? "Birthday treat" : "10% off your next visit";
            code = "SAMPLE-REWARD";
            db.Add(new CustomerReward(seed.TenantId, id, type, title, code, DateTime.UtcNow, DateTime.UtcNow.AddDays(1)));
            await db.SaveChangesAsync();
        }
        var menu = await guest.GetFromJsonAsync<PublicMenuDto>(scan + "/menu");
        var dish = menu!.Categories.Single().Items.Single().Id;
        var percent = type == RewardType.Referral ? 10 : 0;
        (await cashier.PostAsJsonAsync("/api/dining/benefits",
            new { title, percent, freeItem = percent == 0 ? dish : (Guid?)null })).EnsureSuccessStatusCode();
        var mapped = (await Lookup()).GetProperty("rewards").EnumerateArray()
            .Single(r => r.GetProperty("code").GetString() == code);
        Assert.Equal(percent, mapped.GetProperty("checkout").GetProperty("percent").GetDecimal());
        if (percent == 0) Assert.NotNull(mapped.GetProperty("checkout").GetProperty("dish").GetString());
        var manual = await cashier.PostAsJsonAsync($"/api/loyalty/rewards/{mapped.GetProperty("id").GetGuid()}/redeem", new {});
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, manual.StatusCode);
        var shift = await cashier.PostAsJsonAsync("/api/dining/drawer", new { amount = 0 });
        var shiftId = await shift.Content.ReadFromJsonAsync<Guid>();
        using var orderScope = factory.Services.CreateScope();
        var placed = await orderScope.ServiceProvider.GetRequiredService<OrderService>().Place(seed.QrToken,
            new PlaceRequest([new LineRequest(dish, 2, null)], null), null, Guid.NewGuid(), default);
        var order = (await guest.GetFromJsonAsync<OrderView>("/api/public/orders/" + placed.TrackingToken))!;
        foreach (var status in new[] { "Accepted", "Preparing", "Ready", "Served" })
            (await cashier.PatchAsJsonAsync($"/api/orders/{order.Id}/status", new { status })).EnsureSuccessStatusCode();
        var board = await cashier.GetFromJsonAsync<JsonElement>("/api/dining");
        var path = "/api/dining/" + board.GetProperty("seats")[0].GetProperty("id").GetGuid();
        (await cashier.PostAsJsonAsync(path + "/request", new {})).EnsureSuccessStatusCode();
        var bill = await cashier.PostAsJsonAsync(path + "/bill-code", new {});
        var billCode = (await bill.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
        var selection = new { ticket = order.Id, code, billCode, phones = new Dictionary<Guid, string> { [order.Id] = phone } };
        var preview = await cashier.PostAsJsonAsync(path + "/quote", selection);
        preview.EnsureSuccessStatusCode();
        var quote = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(savings, quote.GetProperty("receipt").GetProperty("amounts").GetProperty("discount").GetDecimal());
        async Task<string?> Status() => (await Lookup()).GetProperty("rewards").EnumerateArray()
            .Single(r => r.GetProperty("code").GetString() == code).GetProperty("status").GetString();
        Assert.Equal("Active", await Status());
        var tender = new { selection, shiftId, version = quote.GetProperty("version").GetString(), cash = 29m - savings, card = 0 };
        (await cashier.PostAsJsonAsync(path + "/settle", tender)).EnsureSuccessStatusCode();
        Assert.Equal("Redeemed", await Status());
        Assert.False((await cashier.PostAsJsonAsync(path + "/settle", tender)).IsSuccessStatusCode);
    }
}
