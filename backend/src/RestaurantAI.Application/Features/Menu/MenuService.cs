using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Menu;

/// <summary>
/// Manages digital menu categories, dishes, ingredients, allergens, and availability windows.
/// </summary>
public sealed class MenuService : IMenuService
{
    private const string DefaultAllergenDisclaimer =
        "Please inform your server of any food allergies before ordering. Cross-contact with allergens may occur in shared kitchen preparation areas.";

    private readonly IMenuRepository _menuRepository;
    private readonly IIdentityRepository _identityRepository;
    private readonly ITenantContext _tenantContext;
    private readonly IMenuKnowledgeProvider? _knowledgeProvider;

    public MenuService(
        IMenuRepository menuRepository,
        IIdentityRepository identityRepository,
        ITenantContext tenantContext,
        IMenuKnowledgeProvider? knowledgeProvider = null)
    {
        _menuRepository = menuRepository;
        _identityRepository = identityRepository;
        _tenantContext = tenantContext;
        _knowledgeProvider = knowledgeProvider;
    }

    public async Task<IReadOnlyList<MenuCategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default)
    {
        RequireTenant();
        var categories = await _menuRepository.ListCategoriesAsync(cancellationToken);
        return categories.Select(MapCategory).ToList();
    }

    public async Task<MenuCategoryDto> CreateCategoryAsync(CreateMenuCategoryRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        MenuValidators.ValidateCategory(request.Name, request.Description);

        var restaurant = await _identityRepository.GetCurrentRestaurantAsync(cancellationToken)
                         ?? throw new NotFoundException("Restaurant profile not found for current tenant.");

        var category = new MenuCategory(
            tenantId,
            restaurant.Id,
            request.Name,
            request.Description,
            request.SortOrder,
            request.IsActive);

        await _menuRepository.AddCategoryAsync(category, cancellationToken);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);

        return MapCategory(category);
    }

    public async Task<MenuCategoryDto> UpdateCategoryAsync(Guid id, UpdateMenuCategoryRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        MenuValidators.ValidateCategory(request.Name, request.Description);

        var category = await _menuRepository.GetCategoryByIdAsync(id, cancellationToken)
                       ?? throw new NotFoundException("Menu category not found.");

        category.Update(request.Name, request.Description, request.SortOrder, request.IsActive);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);

        return MapCategory(category);
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        var category = await _menuRepository.GetCategoryByIdAsync(id, cancellationToken)
                       ?? throw new NotFoundException("Menu category not found.");

        _menuRepository.RemoveCategory(category);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);
    }

    public async Task<IReadOnlyList<MenuItemDto>> ListItemsAsync(Guid? categoryId = null, CancellationToken cancellationToken = default)
    {
        RequireTenant();
        var items = await _menuRepository.ListItemsAsync(categoryId, cancellationToken);
        return items.Select(MapItem).ToList();
    }

    public async Task<MenuItemDto> GetItemAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireTenant();
        var item = await _menuRepository.GetItemByIdAsync(id, cancellationToken)
                   ?? throw new NotFoundException("Menu item not found.");
        return MapItem(item);
    }

    public async Task<MenuItemDto> CreateItemAsync(CreateMenuItemRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        MenuValidators.ValidateItem(request.MenuCategoryId, request.Name, request.Description, request.Price, request.ImageUrl);

        var restaurant = await _identityRepository.GetCurrentRestaurantAsync(cancellationToken)
                         ?? throw new NotFoundException("Restaurant profile not found for current tenant.");

        var category = await _menuRepository.GetCategoryByIdAsync(request.MenuCategoryId, cancellationToken)
                       ?? throw new NotFoundException("Menu category not found.");

        var item = new MenuItem(
            tenantId,
            restaurant.Id,
            category.Id,
            request.Name,
            request.Price,
            restaurant.Currency,
            request.Description,
            request.ImageUrl,
            request.IsAvailable,
            request.SortOrder);

        await _menuRepository.AddItemAsync(item, cancellationToken);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);

        var loaded = await _menuRepository.GetItemByIdAsync(item.Id, cancellationToken) ?? item;
        return MapItem(loaded);
    }

    public async Task<MenuItemDto> UpdateItemAsync(Guid id, UpdateMenuItemRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        MenuValidators.ValidateItem(request.MenuCategoryId, request.Name, request.Description, request.Price, request.ImageUrl);

        var item = await _menuRepository.GetItemByIdAsync(id, cancellationToken)
                   ?? throw new NotFoundException("Menu item not found.");

        var category = await _menuRepository.GetCategoryByIdAsync(request.MenuCategoryId, cancellationToken)
                       ?? throw new NotFoundException("Menu category not found.");

        var restaurant = await _identityRepository.GetCurrentRestaurantAsync(cancellationToken)
                         ?? throw new NotFoundException("Restaurant profile not found for current tenant.");

        item.Update(
            category.Id,
            request.Name,
            request.Description,
            request.Price,
            restaurant.Currency,
            request.ImageUrl,
            request.IsAvailable,
            request.SortOrder);

        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);
        var updated = await _menuRepository.GetItemByIdAsync(item.Id, cancellationToken) ?? item;
        return MapItem(updated);
    }

    public async Task<MenuItemDto> ToggleItemAvailabilityAsync(Guid id, bool isAvailable, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        var item = await _menuRepository.GetItemByIdAsync(id, cancellationToken)
                   ?? throw new NotFoundException("Menu item not found.");

        item.SetAvailability(isAvailable);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);

        return MapItem(item);
    }

    public async Task<MenuItemDto> SetAllergenVerificationAsync(Guid id, bool verified, Guid? verifiedByUserId, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        var item = await _menuRepository.GetItemByIdAsync(id, cancellationToken)
                   ?? throw new NotFoundException("Menu item not found.");

        item.SetAllergenVerification(verified, verifiedByUserId, DateTime.UtcNow);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);

        return MapItem(item);
    }

    public async Task DeleteItemAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        var item = await _menuRepository.GetItemByIdAsync(id, cancellationToken)
                   ?? throw new NotFoundException("Menu item not found.");

        _menuRepository.RemoveItem(item);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);
    }

    public async Task<MenuIngredientDto> AddIngredientAsync(Guid itemId, UpsertMenuIngredientRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        MenuValidators.ValidateIngredient(request.Name);

        var item = await _menuRepository.GetItemByIdAsync(itemId, cancellationToken)
                   ?? throw new NotFoundException("Menu item not found.");

        var ingredient = new MenuIngredient(tenantId, item.Id, request.Name, request.IsOptional, request.SortOrder);
        item.SetAllergenVerification(false, null, DateTime.UtcNow);
        await _menuRepository.AddIngredientAsync(ingredient, cancellationToken);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);

        return MapIngredient(ingredient);
    }

    public async Task<MenuIngredientDto> UpdateIngredientAsync(Guid itemId, Guid ingredientId, UpsertMenuIngredientRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        MenuValidators.ValidateIngredient(request.Name);

        var ingredient = await _menuRepository.GetIngredientByIdAsync(ingredientId, cancellationToken)
                         ?? throw new NotFoundException("Menu ingredient not found.");
        if (ingredient.MenuItemId != itemId)
            throw new NotFoundException("Menu ingredient not found on this item.");

        await ClearVerificationAsync(itemId, cancellationToken);
        ingredient.Update(request.Name, request.IsOptional, request.SortOrder);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);

        return MapIngredient(ingredient);
    }

    public async Task DeleteIngredientAsync(Guid itemId, Guid ingredientId, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        var ingredient = await _menuRepository.GetIngredientByIdAsync(ingredientId, cancellationToken)
                         ?? throw new NotFoundException("Menu ingredient not found.");
        if (ingredient.MenuItemId != itemId)
            throw new NotFoundException("Menu ingredient not found on this item.");

        await ClearVerificationAsync(itemId, cancellationToken);
        _menuRepository.RemoveIngredient(ingredient);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);
    }

    public async Task<MenuAllergenDto> AddAllergenAsync(Guid itemId, UpsertMenuAllergenRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        MenuValidators.ValidateAllergen(request.Allergen, request.Severity, request.Notes);

        var item = await _menuRepository.GetItemByIdAsync(itemId, cancellationToken)
                   ?? throw new NotFoundException("Menu item not found.");

        if (item.Allergens.Any(a => a.Allergen == request.Allergen))
            throw new ConflictException($"Allergen '{request.Allergen}' is already recorded on this menu item.");

        var allergen = new MenuAllergen(tenantId, item.Id, request.Allergen, request.Severity, request.Notes);
        item.SetAllergenVerification(false, null, DateTime.UtcNow);
        await _menuRepository.AddAllergenAsync(allergen, cancellationToken);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);

        return MapAllergen(allergen);
    }

    public async Task<MenuAllergenDto> UpdateAllergenAsync(Guid itemId, Guid allergenId, UpsertMenuAllergenRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        MenuValidators.ValidateAllergen(request.Allergen, request.Severity, request.Notes);

        var allergen = await _menuRepository.GetAllergenByIdAsync(allergenId, cancellationToken)
                       ?? throw new NotFoundException("Menu allergen not found.");
        if (allergen.MenuItemId != itemId)
            throw new NotFoundException("Menu allergen not found on this item.");

        await ClearVerificationAsync(itemId, cancellationToken);
        allergen.Update(request.Severity, request.Notes);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);

        return MapAllergen(allergen);
    }

    public async Task DeleteAllergenAsync(Guid itemId, Guid allergenId, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        var allergen = await _menuRepository.GetAllergenByIdAsync(allergenId, cancellationToken)
                       ?? throw new NotFoundException("Menu allergen not found.");
        if (allergen.MenuItemId != itemId)
            throw new NotFoundException("Menu allergen not found on this item.");

        await ClearVerificationAsync(itemId, cancellationToken);
        _menuRepository.RemoveAllergen(allergen);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);
    }

    private async Task ClearVerificationAsync(Guid itemId, CancellationToken cancellationToken)
    {
        var item = await _menuRepository.GetItemByIdAsync(itemId, cancellationToken)
                   ?? throw new NotFoundException("Menu item not found.");
        item.SetAllergenVerification(false, null, DateTime.UtcNow);
    }

    public async Task<MenuAvailabilityDto> AddAvailabilityAsync(Guid itemId, CreateMenuAvailabilityRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        MenuValidators.ValidateAvailability(request.StartTime, request.EndTime);

        var item = await _menuRepository.GetItemByIdAsync(itemId, cancellationToken)
                   ?? throw new NotFoundException("Menu item not found.");

        var availability = new MenuAvailability(
            tenantId,
            item.Id,
            request.DayOfWeek,
            request.StartTime,
            request.EndTime,
            request.IsAvailable,
            request.RestaurantBranchId);

        await _menuRepository.AddAvailabilityAsync(availability, cancellationToken);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);

        return MapAvailability(availability);
    }

    public async Task DeleteAvailabilityAsync(Guid itemId, Guid availabilityId, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        var availability = await _menuRepository.GetAvailabilityByIdAsync(availabilityId, cancellationToken)
                           ?? throw new NotFoundException("Menu availability window not found.");
        if (availability.MenuItemId != itemId)
            throw new NotFoundException("Menu availability window not found on this item.");

        _menuRepository.RemoveAvailability(availability);
        await _menuRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider?.InvalidateTenant(tenantId);
    }

    public async Task<PublicMenuDto> GetPublicMenuAsync(QrResolvedTable table, CancellationToken cancellationToken = default)
    {
        var categories = await _menuRepository.GetPublicCategoriesWithItemsAsync(table.RestaurantId, cancellationToken);
        var localNow = GetBranchLocalDateTime(table.BranchTimeZone);
        var currentDay = localNow.DayOfWeek;
        var currentTime = TimeOnly.FromDateTime(localNow);

        var categoryDtos = categories
            .Where(c => c.IsActive)
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .Select(c =>
            {
                var visibleItems = c.Items
                    .Where(i => i.IsAvailable && IsAvailableInWindow(i, table.BranchId, currentDay, currentTime))
                    .OrderBy(i => i.SortOrder)
                    .ThenBy(i => i.Name)
                    .Select(i => new PublicMenuItemDto(
                        i.Id,
                        i.Name,
                        i.Description,
                        i.Price,
                        i.Currency,
                        i.ImageUrl,
                        i.Ingredients
                            .OrderBy(ing => ing.SortOrder)
                            .ThenBy(ing => ing.Name)
                            .Select(ing => new PublicMenuIngredientDto(ing.Name, ing.IsOptional))
                            .ToList(),
                        i.Allergens
                            .OrderBy(a => a.Allergen)
                            .Select(a => new PublicMenuAllergenDto(a.Allergen, a.Severity, a.Notes))
                            .ToList(),
                        i.AllergenInfoVerified))
                    .ToList();

                return new PublicMenuCategoryDto(c.Id, c.Name, c.Description, c.SortOrder, visibleItems);
            })
            .Where(c => c.Items.Count > 0)
            .ToList();

        return new PublicMenuDto(
            table.RestaurantName,
            table.Currency,
            DefaultAllergenDisclaimer,
            categoryDtos);
    }

    private static bool IsAvailableInWindow(MenuItem item, Guid branchId, DayOfWeek currentDay, TimeOnly currentTime)
    {
        var branchWindows = item.Availabilities
            .Where(a => a.RestaurantBranchId == null || a.RestaurantBranchId == branchId)
            .ToList();

        if (branchWindows.Count == 0)
        {
            return true;
        }

        return branchWindows.Any(w =>
            w.IsAvailable &&
            w.DayOfWeek == currentDay &&
            currentTime >= w.StartTime &&
            currentTime <= w.EndTime);
    }

    private static DateTime GetBranchLocalDateTime(string branchTimeZone)
    {
        var utcNow = DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(branchTimeZone))
            return utcNow;

        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(branchTimeZone);
            return TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
        }
        catch (TimeZoneNotFoundException)
        {
            return utcNow;
        }
        catch (InvalidTimeZoneException)
        {
            return utcNow;
        }
    }

    private Guid RequireTenant()
    {
        if (!_tenantContext.TenantId.HasValue)
            throw new TenantAccessException("Active tenant context is required.");
        return _tenantContext.TenantId.Value;
    }

    private static MenuCategoryDto MapCategory(MenuCategory c) =>
        new(c.Id, c.Name, c.Description, c.SortOrder, c.IsActive);

    private static MenuIngredientDto MapIngredient(MenuIngredient ing) =>
        new(ing.Id, ing.Name, ing.IsOptional, ing.SortOrder);

    private static MenuAllergenDto MapAllergen(MenuAllergen a) =>
        new(a.Id, a.Allergen, a.Severity, a.Notes);

    private static MenuAvailabilityDto MapAvailability(MenuAvailability av) =>
        new(av.Id, av.RestaurantBranchId, av.DayOfWeek, av.StartTime, av.EndTime, av.IsAvailable);

    private static MenuItemDto MapItem(MenuItem item) =>
        new(
            item.Id,
            item.MenuCategoryId,
            item.Category?.Name ?? string.Empty,
            item.Name,
            item.Description,
            item.Price,
            item.Currency,
            item.ImageUrl,
            item.IsAvailable,
            item.SortOrder,
            item.Ingredients.OrderBy(i => i.SortOrder).ThenBy(i => i.Name).Select(MapIngredient).ToList(),
            item.Allergens.OrderBy(a => a.Allergen).Select(MapAllergen).ToList(),
            item.Availabilities.OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime).Select(MapAvailability).ToList(),
            item.AllergenInfoVerified,
            item.AllergenVerifiedAtUtc);
}
