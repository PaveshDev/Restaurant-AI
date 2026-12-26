using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Tenant-scoped persistence operations for digital menu categories, items, ingredients, allergens, and availability.
/// </summary>
public interface IMenuRepository
{
    Task<IReadOnlyList<MenuCategory>> ListCategoriesAsync(CancellationToken cancellationToken = default);
    Task<MenuCategory?> GetCategoryByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddCategoryAsync(MenuCategory category, CancellationToken cancellationToken = default);
    void RemoveCategory(MenuCategory category);

    Task<IReadOnlyList<MenuItem>> ListItemsAsync(Guid? categoryId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MenuCategory>> GetPublicCategoriesWithItemsAsync(Guid restaurantId, CancellationToken cancellationToken = default);
    Task<MenuItem?> GetItemByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddItemAsync(MenuItem item, CancellationToken cancellationToken = default);
    void RemoveItem(MenuItem item);

    Task<MenuIngredient?> GetIngredientByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddIngredientAsync(MenuIngredient ingredient, CancellationToken cancellationToken = default);
    void RemoveIngredient(MenuIngredient ingredient);

    Task<MenuAllergen?> GetAllergenByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAllergenAsync(MenuAllergen allergen, CancellationToken cancellationToken = default);
    void RemoveAllergen(MenuAllergen allergen);

    Task<MenuAvailability?> GetAvailabilityByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAvailabilityAsync(MenuAvailability availability, CancellationToken cancellationToken = default);
    void RemoveAvailability(MenuAvailability availability);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
