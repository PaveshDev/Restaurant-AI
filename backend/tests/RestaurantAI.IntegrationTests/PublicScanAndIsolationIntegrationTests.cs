using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Application.Features.Menu;
using RestaurantAI.Application.Features.Tables;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.IntegrationTests;

public sealed partial class PublicScanAndIsolationIntegrationTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task PublicQrFlow_ScanSignupDuplicateAndMenu_WorksEndToEnd()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        var seeded = await SeedTenantAsync(factory, "Tenant Alpha", "alpha-bistro", "Table 4", isTableActive: true);
        var client = factory.CreateClient();

        // 1. Scan endpoint returns branding + deal without sensitive info
        var scanResponse = await client.GetAsync($"/api/public/scan/{seeded.QrToken}");
        Assert.Equal(HttpStatusCode.OK, scanResponse.StatusCode);

        var scanInfo = await scanResponse.Content.ReadFromJsonAsync<PublicScanInfoDto>(JsonOptions);
        Assert.NotNull(scanInfo);
        Assert.Equal("Tenant Alpha", scanInfo.RestaurantName);
        Assert.Equal("Table 4", scanInfo.TableLabel);
        Assert.Equal(14, scanInfo.WelcomeDealValidDays);

        // 2. Signup issues a welcome reward code
        var signupRes1 = await client.PostAsJsonAsync($"/api/public/scan/{seeded.QrToken}/signup", new
        {
            name = "Mary Johnson",
            phone = "077 123 4567",
            email = "mary@example.com",
            birthday = "1995-04-12",
            marketingSmsOptIn = true,
            marketingEmailOptIn = false
        });
        Assert.Equal(HttpStatusCode.OK, signupRes1.StatusCode);
        var reward1 = await signupRes1.Content.ReadFromJsonAsync<PublicSignupResponse>(JsonOptions);
        Assert.NotNull(reward1);
        Assert.True(reward1.RewardIssued);
        Assert.False(reward1.AlreadyClaimed);
        Assert.False(string.IsNullOrWhiteSpace(reward1.RewardCode));

        // 3. Duplicate phone does NOT issue a second reward
        var signupRes2 = await client.PostAsJsonAsync($"/api/public/scan/{seeded.QrToken}/signup", new
        {
            name = "Mary Johnson",
            phone = "+94771234567",
            email = "mary@example.com",
            birthday = "1995-04-12",
            marketingSmsOptIn = true,
            marketingEmailOptIn = true
        });
        Assert.Equal(HttpStatusCode.Conflict, signupRes2.StatusCode);

        // 4. Menu endpoint returns only available items with ingredients & allergens
        var menuRes = await client.GetAsync($"/api/public/scan/{seeded.QrToken}/menu");
        Assert.Equal(HttpStatusCode.OK, menuRes.StatusCode);
        var menu = await menuRes.Content.ReadFromJsonAsync<PublicMenuDto>(JsonOptions);
        Assert.NotNull(menu);
        Assert.Single(menu.Categories);
        var dish = Assert.Single(menu.Categories[0].Items);
        Assert.Equal("Tenant Alpha Dish", dish.Name);
        Assert.Single(dish.Ingredients);
        Assert.Single(dish.Allergens);
    }

    [Fact]
    public async Task PublicQrEndpoints_InvalidOrInactiveToken_Returns404()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        var inactive = await SeedTenantAsync(factory, "Inactive Table Rest", "inactive-rest", "Table 9", isTableActive: false);
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/public/scan/does-not-exist-token")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/public/scan/{inactive.QrToken}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/public/scan/{inactive.QrToken}/menu")).StatusCode);

        var signupRes = await client.PostAsJsonAsync($"/api/public/scan/{inactive.QrToken}/signup", new
        {
            name = "Mary",
            phone = "+12024561112",
            email = "mary@example.com",
            birthday = "1995-04-12",
            marketingSmsOptIn = false,
            marketingEmailOptIn = false
        });
        Assert.Equal(HttpStatusCode.NotFound, signupRes.StatusCode);
    }

    [Fact]
    public async Task CrossTenantIsolation_QrTokenAndStaffJwtCannotAccessOtherTenantData()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        var tenantA = await SeedTenantAsync(factory, "Restaurant A", "rest-a", "Table A1", isTableActive: true);
        var tenantB = await SeedTenantAsync(factory, "Restaurant B", "rest-b", "Table B1", isTableActive: true);

        var anonClient = factory.CreateClient();

        // Attacker tries to spoof X-Tenant-Id header + tenantId query while scanning Tenant A's QR token
        var menuReq = new HttpRequestMessage(HttpMethod.Get, $"/api/public/scan/{tenantA.QrToken}/menu?tenantId={tenantB.TenantId}");
        menuReq.Headers.Add("X-Tenant-Id", tenantB.TenantId.ToString());
        var menuRes = await anonClient.SendAsync(menuReq);
        Assert.Equal(HttpStatusCode.OK, menuRes.StatusCode);
        var menu = await menuRes.Content.ReadFromJsonAsync<PublicMenuDto>(JsonOptions);
        Assert.NotNull(menu);
        Assert.Equal("Restaurant A", menu.RestaurantName);
        Assert.DoesNotContain(menu.Categories.SelectMany(c => c.Items), i => i.Name.Contains("Restaurant B"));

        // Customer signs up at Tenant B first, then same phone signs up at Tenant A -> completely isolated customers & rewards
        var signupB = await anonClient.PostAsJsonAsync($"/api/public/scan/{tenantB.QrToken}/signup", new
        {
            name = "Bob B",
            phone = "+12024561999",
            email = "bob@b.com",
            birthday = "1990-01-15",
            marketingSmsOptIn = false,
            marketingEmailOptIn = false
        });
        Assert.Equal(HttpStatusCode.OK, signupB.StatusCode);

        var signupA = await anonClient.PostAsJsonAsync($"/api/public/scan/{tenantA.QrToken}/signup", new
        {
            name = "Bob A",
            phone = "+12024561999",
            email = "bob@a.com",
            birthday = "1990-01-15",
            marketingSmsOptIn = true,
            marketingEmailOptIn = false
        });
        Assert.Equal(HttpStatusCode.OK, signupA.StatusCode);
        var rewardA = await signupA.Content.ReadFromJsonAsync<PublicSignupResponse>(JsonOptions);
        Assert.NotNull(rewardA);
        Assert.True(rewardA.RewardIssued); // Isolated per tenant!

        // Staff of Tenant A cannot see Tenant B's tables, menu items, or customers
        var staffClientA = factory.CreateClient();
        staffClientA.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tenantA.OwnerJwt);

        var tablesA = await staffClientA.GetFromJsonAsync<List<TableDto>>("/api/tables", JsonOptions);
        Assert.NotNull(tablesA);
        Assert.All(tablesA, t => Assert.Equal("Table A1", t.Label));

        var menuItemsA = await staffClientA.GetFromJsonAsync<List<MenuItemDto>>("/api/menu/items", JsonOptions);
        Assert.NotNull(menuItemsA);
        Assert.DoesNotContain(menuItemsA, i => i.Name.Contains("Restaurant B"));

        var customersA = await staffClientA.GetFromJsonAsync<PagedResult<CustomerListItemDto>>("/api/customers", JsonOptions);
        Assert.NotNull(customersA);
        var onlyCustomerA = Assert.Single(customersA.Items);
        Assert.Equal("Bob A", onlyCustomerA.Name);

        // Staff A trying to fetch Tenant B's customer by ID gets 404
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customerBId = await db.Customers.IgnoreQueryFilters()
            .Where(c => c.TenantId == tenantB.TenantId)
            .Select(c => c.Id)
            .FirstAsync();

        var crossCustomerRes = await staffClientA.GetAsync($"/api/customers/{customerBId}");
        Assert.Equal(HttpStatusCode.NotFound, crossCustomerRes.StatusCode);
    }

    [Fact]
    public async Task PublicSignup_ExceedingRateLimit_Returns429()
    {
        await using var factory = new CustomWebApplicationFactory(signupIpLimitPerMinute: 2, signupTokenLimitPerMinute: 10);
        await factory.InitializeAsync();

        var seeded = await SeedTenantAsync(factory, "Rate Limit Bistro", "rate-limit", "Table 1", isTableActive: true);
        var client = factory.CreateClient();

        for (var i = 0; i < 2; i++)
        {
            var okRes = await client.PostAsJsonAsync($"/api/public/scan/{seeded.QrToken}/signup", new
            {
                name = $"Guest {i}",
                phone = $"+1202456110{i}",
                email = $"guest{i}@example.com",
                birthday = "1992-06-01",
                marketingSmsOptIn = false,
                marketingEmailOptIn = false
            });
            Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
        }

        var throttled = await client.PostAsJsonAsync($"/api/public/scan/{seeded.QrToken}/signup", new
        {
            name = "Guest 3",
            phone = "+12024561109",
            email = "guest3@example.com",
            birthday = "1992-06-01",
            marketingSmsOptIn = false,
            marketingEmailOptIn = false
        });
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
    }

    [Fact]
    public async Task PublicChatFlow_AndCrossTenantIsolation_WorksEndToEnd()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();

        var tenantA = await SeedTenantAsync(factory, "Alpha Kitchen", "alpha-kitchen", "Table A1", isTableActive: true);
        var tenantB = await SeedTenantAsync(factory, "Beta Bistro", "beta-bistro", "Table B1", isTableActive: true);
        var client = factory.CreateClient();

        // Invalid token returns 404
        var invalidChat = await client.PostAsJsonAsync("/api/public/scan/missing-token/chat", new { message = "Hello" });
        Assert.Equal(HttpStatusCode.NotFound, invalidChat.StatusCode);

        // Tenant A chat returns grounded dish cards from Tenant A only
        var chatRes = await client.PostAsJsonAsync($"/api/public/scan/{tenantA.QrToken}/chat", new
        {
            message = "What dishes do you have?"
        });
        Assert.Equal(HttpStatusCode.OK, chatRes.StatusCode);
        var chatPayload = await chatRes.Content.ReadFromJsonAsync<PublicChatResponse>(JsonOptions);
        Assert.NotNull(chatPayload);
        Assert.Contains("Alpha Kitchen", chatPayload.Reply);
        var dish = Assert.Single(chatPayload.Dishes);
        Assert.Equal("Alpha Kitchen Dish", dish.Name);

        // Tenant A history reload returns conversation messages
        var historyRes = await client.GetAsync($"/api/public/scan/{tenantA.QrToken}/chat/{chatPayload.ConversationId}");
        Assert.Equal(HttpStatusCode.OK, historyRes.StatusCode);
        var history = await historyRes.Content.ReadFromJsonAsync<PublicChatHistoryResponse>(JsonOptions);
        Assert.NotNull(history);
        Assert.Equal(2, history.Messages.Count);

        // Tenant B QR token CANNOT access Tenant A's conversationId (returns 404)
        var crossHistory = await client.GetAsync($"/api/public/scan/{tenantB.QrToken}/chat/{chatPayload.ConversationId}");
        Assert.Equal(HttpStatusCode.NotFound, crossHistory.StatusCode);

        var crossPost = await client.PostAsJsonAsync($"/api/public/scan/{tenantB.QrToken}/chat", new
        {
            conversationId = chatPayload.ConversationId,
            message = "Show history"
        });
        Assert.Equal(HttpStatusCode.NotFound, crossPost.StatusCode);
    }

    [Fact]
    public async Task PublicChat_ExceedingRateLimit_Returns429()
    {
        await using var factory = new CustomWebApplicationFactory(chatIpLimitPerMinute: 2, chatTokenLimitPerMinute: 10);
        await factory.InitializeAsync();

        var tenantA = await SeedTenantAsync(factory, "Alpha Kitchen", "alpha-kitchen", "Table A1", isTableActive: true);
        var client = factory.CreateClient();

        for (var i = 0; i < 2; i++)
        {
            var ok = await client.PostAsJsonAsync($"/api/public/scan/{tenantA.QrToken}/chat", new
            {
                message = $"Dish question {i}"
            });
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        var chatThrottled = await client.PostAsJsonAsync($"/api/public/scan/{tenantA.QrToken}/chat", new
        {
            message = "One more"
        });
        Assert.Equal(HttpStatusCode.TooManyRequests, chatThrottled.StatusCode);
    }

    [Fact]
    public async Task AreaWaiter_SeesOwnFloorAndCannotClaimAnotherArea()
    {
        await using var factory = new CustomWebApplicationFactory();
        await factory.InitializeAsync();
        var seed = await SeedTenantAsync(factory, "Lotus", "lotus", "Dining Table 1", true);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var dining = await db.RestaurantTables.IgnoreQueryFilters().SingleAsync(t => t.TenantId == seed.TenantId);
        var garden = new RestaurantTable(seed.TenantId, seed.RestaurantId, dining.RestaurantBranchId,
            "Garden Table 1", scope.ServiceProvider.GetRequiredService<IQrTokenGenerator>().GenerateToken());
        var waiter = new User(seed.TenantId, "floor@example.test", "hash", "Dining", "One",
            UserRole.RestaurantStaff) { ServiceArea = "Dining" };
        db.Add(garden);
        db.Add(waiter);
        db.Add(new Seating(garden, null));
        await db.SaveChangesAsync();

        using var client = factory.CreateClient();
        var (jwt, _) = scope.ServiceProvider.GetRequiredService<IJwtTokenGenerator>().GenerateAccessToken(waiter);
        client.DefaultRequestHeaders.Authorization = new("Bearer", jwt);
        var board = await client.GetFromJsonAsync<JsonElement>("/api/dining");
        Assert.Equal("Dining", board.GetProperty("area").GetString());
        Assert.Equal(dining.Id, Assert.Single(board.GetProperty("tables").EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Empty(board.GetProperty("seats").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/dining/menu/" + garden.Id)).StatusCode);
        var claim = await client.PostAsJsonAsync("/api/dining/assign", new { tableId = garden.Id, waiterId = waiter.Id });
        Assert.Equal(HttpStatusCode.NotFound, claim.StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", seed.OwnerJwt);
        var all = await client.GetFromJsonAsync<JsonElement>("/api/dining");
        Assert.Equal(2, all.GetProperty("tables").GetArrayLength());
        Assert.Single(all.GetProperty("seats").EnumerateArray());
    }

    private static async Task<SeededTenant> SeedTenantAsync(
        CustomWebApplicationFactory factory,
        string restaurantName,
        string slug,
        string tableLabel,
        bool isTableActive)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var qrTokens = scope.ServiceProvider.GetRequiredService<IQrTokenGenerator>();
        var jwtGen = scope.ServiceProvider.GetRequiredService<IJwtTokenGenerator>();

        var tenant = new Tenant(restaurantName, slug, $"owner@{slug}.test", "+15550100");
        var restaurant = new Restaurant(tenant.Id, restaurantName, slug, "Modern", googleReviewUrl: "https://g.page/r/example/review");
        var branch = new RestaurantBranch(tenant.Id, restaurant.Id, "Main", "123 Way", "Austin");
        var owner = new User(tenant.Id, $"owner@{slug}.test", "hash", "Owner", slug, UserRole.RestaurantOwner);
        var table = new RestaurantTable(tenant.Id, restaurant.Id, branch.Id, tableLabel, qrTokens.GenerateToken(), isTableActive);

        var category = new MenuCategory(tenant.Id, restaurant.Id, "Specials", sortOrder: 1);
        var availableItem = new MenuItem(tenant.Id, restaurant.Id, category.Id, $"{restaurantName} Dish", 14.50m, restaurant.Currency, "Signature dish", isAvailable: true);
        var hiddenItem = new MenuItem(tenant.Id, restaurant.Id, category.Id, $"{restaurantName} Hidden", 99.00m, restaurant.Currency, "Sold out", isAvailable: false);
        var ingredient = new MenuIngredient(tenant.Id, availableItem.Id, "Sea Salt");
        var allergen = new MenuAllergen(tenant.Id, availableItem.Id, Allergen.Dairy, AllergenSeverity.Contains);

        var plan = await db.SubscriptionPlans.FirstOrDefaultAsync();
        if (plan == null)
        {
            plan = new SubscriptionPlan("test", "Testing", 0, 2, 1000, 1000);
            db.SubscriptionPlans.Add(plan);
        }
        db.Subscriptions.Add(new Subscription(tenant.Id, plan.Id, SubscriptionStatus.Active, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddYears(1)));
        await db.Tenants.AddAsync(tenant);
        await db.Restaurants.AddAsync(restaurant);
        await db.RestaurantBranches.AddAsync(branch);
        await db.Users.AddAsync(owner);
        await db.RestaurantTables.AddAsync(table);
        await db.MenuCategories.AddAsync(category);
        await db.MenuItems.AddRangeAsync(availableItem, hiddenItem);
        await db.MenuIngredients.AddAsync(ingredient);
        await db.MenuAllergens.AddAsync(allergen);
        await db.SaveChangesAsync();

        var (jwt, _) = jwtGen.GenerateAccessToken(owner);
        return new SeededTenant(tenant.Id, restaurant.Id, table.QrToken, jwt);
    }

    private sealed record SeededTenant(Guid TenantId, Guid RestaurantId, string QrToken, string OwnerJwt);
}
