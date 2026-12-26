using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Persistence.Seed;

/// <summary>
/// Idempotent baseline seeder for SaaS subscription tiers and development demo menu data.
/// </summary>
public static class DatabaseSeeder
{
    public static async Task SeedPlansAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        if (await dbContext.SubscriptionPlans.AnyAsync(cancellationToken))
        {
            return;
        }

        var plans = new[]
        {
            new SubscriptionPlan("starter", "Starter", 99m, 1, 2_500, 1_000),
            new SubscriptionPlan("growth", "Growth", 199m, 3, 10_000, 5_000),
            new SubscriptionPlan("pro", "Pro Enterprise", 399m, 15, 50_000, 25_000)
        };

        await dbContext.SubscriptionPlans.AddRangeAsync(plans, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Seeds a small demo menu and QR table for local development only when no menu categories exist yet.
    /// </summary>
    public static async Task SeedDemoOrdersAsync(ApplicationDbContext db)
    {
        var restaurant = await db.Restaurants.IgnoreQueryFilters()
            .SingleOrDefaultAsync(r => r.Slug == "olive-vine-demo");
        if (restaurant == null || await db.Orders.IgnoreQueryFilters().AnyAsync(o => o.TenantId == restaurant.TenantId))
            return;
        var tables = await db.RestaurantTables.IgnoreQueryFilters().Where(t => t.RestaurantId == restaurant.Id).Take(2).ToListAsync();
        var dishes = await db.MenuItems.IgnoreQueryFilters().Where(i => i.RestaurantId == restaurant.Id && i.IsAvailable).Take(2).ToListAsync();
        for (var index = 0; index < Math.Min(tables.Count, dishes.Count); index++)
        {
            var table = tables[index];
            var dish = dishes[index];
            var order = new Order(restaurant.TenantId, restaurant.Id, table.RestaurantBranchId, table.Id,
                table.Label, null, index + 1, dish.Currency, index == 0 ? "Demo - sesame allergy" : null, Guid.NewGuid());
            order.Add(dish.Id, dish.Name, dish.Currency, dish.Price, 1, null);
            db.Orders.Add(order);
        }
        await db.SaveChangesAsync();
    }

    public static async Task SeedDevelopmentDemoMenuAsync(
        ApplicationDbContext dbContext,
        IQrTokenGenerator qrTokenGenerator,
        CancellationToken cancellationToken = default)
    {
        if (await dbContext.MenuCategories.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var restaurant = await dbContext.Restaurants
            .IgnoreQueryFilters()
            .Include(r => r.Branches)
            .FirstOrDefaultAsync(cancellationToken);

        if (restaurant is null)
        {
            var tenant = new Tenant("Olive & Vine Demo", "olive-vine-demo", "demo@olivevine.local", "+94771234567");
            restaurant = new Restaurant(tenant.Id, "Olive & Vine Demo", "olive-vine-demo", "Mediterranean");
            var branch = new RestaurantBranch(tenant.Id, restaurant.Id, "Main Dining Room", "100 Harbor Way", "Austin", "+94771234567");

            await dbContext.Tenants.AddAsync(tenant, cancellationToken);
            await dbContext.Restaurants.AddAsync(restaurant, cancellationToken);
            await dbContext.RestaurantBranches.AddAsync(branch, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            restaurant = await dbContext.Restaurants
                .IgnoreQueryFilters()
                .Include(r => r.Branches)
                .FirstAsync(r => r.Id == restaurant.Id, cancellationToken);
        }

        var firstBranch = restaurant.Branches.FirstOrDefault();
        if (firstBranch is not null && !await dbContext.RestaurantTables.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            var table1 = new RestaurantTable(restaurant.TenantId, restaurant.Id, firstBranch.Id, "Table 1", qrTokenGenerator.GenerateToken());
            var table2 = new RestaurantTable(restaurant.TenantId, restaurant.Id, firstBranch.Id, "Patio 2", qrTokenGenerator.GenerateToken());
            await dbContext.RestaurantTables.AddRangeAsync([table1, table2], cancellationToken);
        }

        var starters = new MenuCategory(restaurant.TenantId, restaurant.Id, "Starters", "Shareable small plates", 1);
        var mains = new MenuCategory(restaurant.TenantId, restaurant.Id, "Mains", "Wood-fired & seasonal entrees", 2);
        var desserts = new MenuCategory(restaurant.TenantId, restaurant.Id, "Desserts", "House-made sweets", 3);

        await dbContext.MenuCategories.AddRangeAsync([starters, mains, desserts], cancellationToken);

        var hummus = new MenuItem(restaurant.TenantId, restaurant.Id, starters.Id, "Whipped Herb Hummus", 1150m, restaurant.Currency, "Creamy chickpea puree with warm za'atar flatbread.", imageUrl: "https://res.cloudinary.com/sywxhgqj/image/upload/v1798168564/restaurantai/menu/whipped-herb-hummus-eea2dcfa13bb6be4.png", sortOrder: 1);
        var calamari = new MenuItem(restaurant.TenantId, restaurant.Id, starters.Id, "Crispy Calamari", 1500m, restaurant.Currency, "Lightly dusted squid with lemon-garlic aioli.", imageUrl: "https://res.cloudinary.com/sywxhgqj/image/upload/v1798167931/restaurantai/menu/crispy-calamari-c339ddf15ff14786.png", sortOrder: 2);
        var lemonChicken = new MenuItem(restaurant.TenantId, restaurant.Id, mains.Id, "Herb-Grilled Chicken Breast", 2200m, restaurant.Currency, "Free-range chicken grilled with rosemary, olive oil, and roasted vegetables.", imageUrl: "https://res.cloudinary.com/sywxhgqj/image/upload/v1798168567/restaurantai/menu/herb-grilled-chicken-177abc0dbb85c93e.png", sortOrder: 1);
        lemonChicken.SetAllergenVerification(true, null, DateTime.UtcNow);
        var salmon = new MenuItem(restaurant.TenantId, restaurant.Id, mains.Id, "Grilled Herb Salmon", 2600m, restaurant.Currency, "Charred lemon, roasted asparagus, and olive oil.", imageUrl: "https://res.cloudinary.com/sywxhgqj/image/upload/v1798168047/restaurantai/menu/grilled-herb-salmon-167ce4d12841db0b.png", sortOrder: 2);
        var tiramisu = new MenuItem(restaurant.TenantId, restaurant.Id, desserts.Id, "Classic Tiramisu", 1000m, restaurant.Currency, "Espresso-soaked ladyfingers and mascarpone cream.", imageUrl: "https://res.cloudinary.com/sywxhgqj/image/upload/v1798167966/restaurantai/menu/classic-tiramisu-3d37e75543596623.png", sortOrder: 1);

        await dbContext.MenuItems.AddRangeAsync([hummus, calamari, lemonChicken, salmon, tiramisu], cancellationToken);

        await dbContext.MenuIngredients.AddRangeAsync(
        [
            new MenuIngredient(restaurant.TenantId, hummus.Id, "Chickpeas", sortOrder: 1),
            new MenuIngredient(restaurant.TenantId, hummus.Id, "Tahini", sortOrder: 2),
            new MenuIngredient(restaurant.TenantId, hummus.Id, "Warm Flatbread", isOptional: true, sortOrder: 3),
            new MenuIngredient(restaurant.TenantId, calamari.Id, "Squid", sortOrder: 1),
            new MenuIngredient(restaurant.TenantId, calamari.Id, "Garlic Aioli", isOptional: true, sortOrder: 2),
            new MenuIngredient(restaurant.TenantId, lemonChicken.Id, "Chicken Breast", sortOrder: 1),
            new MenuIngredient(restaurant.TenantId, lemonChicken.Id, "Rosemary & Olive Oil", sortOrder: 2),
            new MenuIngredient(restaurant.TenantId, lemonChicken.Id, "Roasted Seasonal Vegetables", sortOrder: 3),
            new MenuIngredient(restaurant.TenantId, salmon.Id, "Atlantic Salmon", sortOrder: 1),
            new MenuIngredient(restaurant.TenantId, salmon.Id, "Asparagus", sortOrder: 2),
            new MenuIngredient(restaurant.TenantId, tiramisu.Id, "Mascarpone", sortOrder: 1),
            new MenuIngredient(restaurant.TenantId, tiramisu.Id, "Espresso", sortOrder: 2)
        ], cancellationToken);

        await dbContext.RestaurantKnowledges.AddAsync(
            new RestaurantKnowledge(
                restaurant.TenantId,
                restaurant.Id,
                "Shared Fryer Cross-Contact",
                "Our deep fryer is shared with breaded items containing gluten and shellfish."),
            cancellationToken);

        await dbContext.MenuAllergens.AddRangeAsync(
        [
            new MenuAllergen(restaurant.TenantId, hummus.Id, Allergen.Sesame, AllergenSeverity.Contains, "From tahini"),
            new MenuAllergen(restaurant.TenantId, hummus.Id, Allergen.Gluten, AllergenSeverity.Contains, "In flatbread"),
            new MenuAllergen(restaurant.TenantId, calamari.Id, Allergen.Shellfish, AllergenSeverity.MayContain, "Shared fryer"),
            new MenuAllergen(restaurant.TenantId, calamari.Id, Allergen.Eggs, AllergenSeverity.Contains, "In aioli"),
            new MenuAllergen(restaurant.TenantId, salmon.Id, Allergen.Fish, AllergenSeverity.Contains),
            new MenuAllergen(restaurant.TenantId, tiramisu.Id, Allergen.Dairy, AllergenSeverity.Contains),
            new MenuAllergen(restaurant.TenantId, tiramisu.Id, Allergen.Gluten, AllergenSeverity.Contains),
            new MenuAllergen(restaurant.TenantId, tiramisu.Id, Allergen.Eggs, AllergenSeverity.Contains)
        ], cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
