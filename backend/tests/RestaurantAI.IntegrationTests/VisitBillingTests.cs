using System.Net;
using Microsoft.EntityFrameworkCore;
using RestaurantAI.Infrastructure.Persistence.Context;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAI.Application.Features.Menu;
using System.Net.Http.Json;
using System.Text.Json;
using RestaurantAI.Application.Features.Orders;

namespace RestaurantAI.IntegrationTests;

public sealed partial class PublicScanAndIsolationIntegrationTests
{
    [Fact]
    public async Task MemberPhone_PricesEachPaidSeatingOnce_AndReversesRefunds()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var seed = await SeedTenantAsync(factory, "Lotus", "lotus", "Garden", true);
        using var cashier = factory.CreateClient();
        using var guest = factory.CreateClient();
        cashier.DefaultRequestHeaders.Authorization = new("Bearer", seed.OwnerJwt);
        const string phone = "0771234567";
        var signup = new { name = "Member", phone, email = "member@example.test", birthday = "1995-04-12" };
        var url = $"/api/public/scan/{seed.QrToken}/signup";
        (await guest.PostAsJsonAsync(url, signup)).EnsureSuccessStatusCode();
        var duplicate = await guest.PostAsJsonAsync(url, signup with { phone = "0771234568", email = "MEMBER@example.test" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var drawer = await cashier.PostAsJsonAsync("/api/dining/drawer", new { amount = 0 });
        var shiftId = await drawer.Content.ReadFromJsonAsync<Guid>();
        var member = await cashier.PostAsJsonAsync("/api/loyalty/lookup", new { phone });
        var id = (await member.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        async Task<int> Visits() => (await cashier.GetFromJsonAsync<JsonElement>("/api/customers/" + id))
            .GetProperty("visits").GetArrayLength();
        Assert.Equal(0, await Visits());
        var menu = await guest.GetFromJsonAsync<PublicMenuDto>($"/api/public/scan/{seed.QrToken}/menu");
        var dish = menu!.Categories.Single().Items.Single().Id;
        for (var visit = 1; visit <= 11; visit++)
        {
            var phones = new Dictionary<Guid, string>();
            for (var i = 0; i < (visit == 2 ? 2 : 1); i++)
            {
                using var scope = factory.Services.CreateScope();
                var ticket = await scope.ServiceProvider.GetRequiredService<OrderService>().Place(seed.QrToken,
                    new PlaceRequest([new LineRequest(dish, 2, null)], null), null, Guid.NewGuid(), default);
                var order = (await guest.GetFromJsonAsync<OrderView>("/api/public/orders/" + ticket.TrackingToken))!;
                foreach (var status in new[] { "Accepted", "Preparing", "Ready", "Served" })
                    (await cashier.PatchAsJsonAsync($"/api/orders/{order.Id}/status", new { status })).EnsureSuccessStatusCode();
                phones.Add(order.Id, "+94771234567");
            }
            var seats = (await cashier.GetFromJsonAsync<JsonElement>("/api/dining")).GetProperty("seats");
            var path = "/api/dining/" + seats[0].GetProperty("id").GetGuid();
            async Task<string> RequestCode()
            {
                (await cashier.PostAsJsonAsync(path + "/request", new {})).EnsureSuccessStatusCode();
                var response = await cashier.PostAsJsonAsync(path + "/bill-code", new {});
                return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
            }
            if (visit == 1)
            {
                var legacy = await cashier.PostAsJsonAsync($"/api/loyalty/orders/{phones.Keys.Single()}/paid", new {});
                Assert.Equal(HttpStatusCode.Conflict, legacy.StatusCode);
                Assert.False((await cashier.PostAsJsonAsync(path + "/quote", new { phones })).IsSuccessStatusCode);
                var old = await RequestCode();
                (await cashier.PostAsJsonAsync(path + "/reopen", new {})).EnsureSuccessStatusCode();
                Assert.NotEqual(old, await RequestCode());
                Assert.False((await cashier.PostAsJsonAsync(path + "/quote", new { phones, billCode = old })).IsSuccessStatusCode);
            }
            var selection = new { phones, billCode = await RequestCode() };
            if (visit == 1)
            {
                var found = await cashier.PostAsJsonAsync("/api/dining/find-bill", new { selection.billCode });
                var mismatch = await cashier.PostAsJsonAsync($"/api/dining/{Guid.NewGuid()}/quote", selection);
                Assert.Equal(HttpStatusCode.Conflict, mismatch.StatusCode);
                var match = await found.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal(seats[0].GetProperty("id").GetGuid(), match.GetProperty("id").GetGuid());
                Assert.Equal("Garden", match.GetProperty("receipt").GetProperty("table").GetString());
                Assert.Equal(29m, match.GetProperty("receipt").GetProperty("amounts").GetProperty("total").GetDecimal());
                Assert.Equal(selection.billCode, await RequestCode());
                async Task<JsonElement> Search(string prefix)
                {
                    var result = await cashier.PostAsJsonAsync(path + "/member-search", new { selection.billCode, prefix });
                    result.EnsureSuccessStatusCode();
                    return await result.Content.ReadFromJsonAsync<JsonElement>();
                }
                var first = await Search("0");
                Assert.False(first.GetProperty("complete").GetBoolean());
                Assert.Equal("Member", first.GetProperty("matches")[0].GetProperty("name").GetString());
                Assert.Equal(phone, first.GetProperty("matches")[0].GetProperty("phone").GetString());
                Assert.Equal("+94771234567", (await Search("+94 77")).GetProperty("matches")[0].GetProperty("phone").GetString());
                Assert.Empty((await Search("070")).GetProperty("matches").EnumerateArray());
                Assert.True((await Search(phone)).GetProperty("complete").GetBoolean());
                Assert.Equal(HttpStatusCode.Conflict, (await cashier.PostAsJsonAsync(path + "/member-search",
                    new { billCode = "INVALID!", prefix = "0" })).StatusCode);

                var newMember = signup with { phone = "0771234568", email = "new@example.test" };
                var ticket = phones.Keys.Single();
                var unknown = new { selection.billCode, phones = new Dictionary<Guid, string> { [ticket] = newMember.phone } };
                async Task<JsonElement> CheckPhone()
                {
                    var response = await cashier.PostAsJsonAsync(path + "/quote", unknown);
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadFromJsonAsync<JsonElement>();
                }
                var pending = await CheckPhone();
                Assert.Equal(ticket, pending.GetProperty("missing")[0].GetGuid());
                Assert.Equal(JsonValueKind.Null, pending.GetProperty("version").ValueKind);
                var enrollment = new { selection.billCode, ticket, member = newMember, consent = true };
                Assert.False((await cashier.PostAsJsonAsync(path + "/enroll", enrollment with { consent = false })).IsSuccessStatusCode);
                (await cashier.PostAsJsonAsync(path + "/enroll", enrollment)).EnsureSuccessStatusCode();
                Assert.Equal(2, (await Search("0771")).GetProperty("matches").GetArrayLength());
                Assert.Single((await Search("0771234568")).GetProperty("matches").EnumerateArray());
                Assert.Equal(HttpStatusCode.Conflict, (await cashier.PostAsJsonAsync(path + "/enroll", enrollment)).StatusCode);
                var registered = await CheckPhone();
                Assert.Equal(0, registered.GetProperty("missing").GetArrayLength());
                Assert.Equal(1, registered.GetProperty("receipt").GetProperty("visits")[0].GetProperty("visit").GetInt32());
            }
            var preview = await cashier.PostAsJsonAsync(path + "/quote", selection);
            preview.EnsureSuccessStatusCode();
            var q = await preview.Content.ReadFromJsonAsync<JsonElement>();
            var receipt = q.GetProperty("receipt");
            Assert.Equal(visit, receipt.GetProperty("visits")[0].GetProperty("visit").GetInt32());
            var expected = visit switch { 2 => 58m, < 4 => 29m, < 6 => 27.55m, < 11 => 26.71m, _ => 26.10m };
            Assert.Equal(expected, receipt.GetProperty("amounts").GetProperty("total").GetDecimal());
            Assert.Equal(visit - 1, await Visits());
            var tender = new { selection, shiftId, version = q.GetProperty("version").GetString(), cash = expected, card = 0 };
            if (visit == 1)
            {
                var wrong = tender with { selection = selection with { billCode = "INVALID!" } };
                Assert.False((await cashier.PostAsJsonAsync(path + "/settle", wrong)).IsSuccessStatusCode);
                Assert.Equal(0, await Visits());
            }
            var pay = await cashier.PostAsJsonAsync(path + "/settle", tender);
            pay.EnsureSuccessStatusCode();
            if (visit == 1)
                Assert.Equal(HttpStatusCode.Conflict, (await cashier.PostAsJsonAsync("/api/dining/find-bill", new { selection.billCode })).StatusCode);
            Assert.False((await cashier.PostAsJsonAsync(path + "/settle", tender)).IsSuccessStatusCode);
            Assert.Equal(visit, await Visits());
            // Simulate earlier visits without hitting the per-table ten-minute safety limit.
            using var history = factory.Services.CreateScope();
            var db = history.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Orders.IgnoreQueryFilters().Where(x => phones.Keys.ToArray().Contains(x.Id))
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.CreatedAtUtc, DateTime.UtcNow.AddDays(visit - 12)));
            if (visit == 11)
            {
                var bill = await pay.Content.ReadFromJsonAsync<Guid>();
                (await cashier.PostAsJsonAsync("/api/dining/refund/" + bill, new { shiftId, reason = "Return" })).EnsureSuccessStatusCode();
                Assert.Equal(10, await Visits());
            }
        }
    }
}
