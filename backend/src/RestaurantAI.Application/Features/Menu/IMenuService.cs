using RestaurantAI.Application.Interfaces;

namespace RestaurantAI.Application.Features.Menu;

public interface IMenuService
{
    Task<IReadOnlyList<MenuCategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default);
    Task<MenuCategoryDto> CreateCategoryAsync(CreateMenuCategoryRequest request, CancellationToken cancellationToken = default);
    Task<MenuCategoryDto> UpdateCategoryAsync(Guid id, UpdateMenuCategoryRequest request, CancellationToken cancellationToken = default);
    Task DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MenuItemDto>> ListItemsAsync(Guid? categoryId = null, CancellationToken cancellationToken = default);
    Task<MenuItemDto> GetItemAsync(Guid id, CancellationToken cancellationToken = default);
    Task<MenuItemDto> CreateItemAsync(CreateMenuItemRequest request, CancellationToken cancellationToken = default);
    Task<MenuItemDto> UpdateItemAsync(Guid id, UpdateMenuItemRequest request, CancellationToken cancellationToken = default);
    Task<MenuItemDto> ToggleItemAvailabilityAsync(Guid id, bool isAvailable, CancellationToken cancellationToken = default);
    Task<MenuItemDto> SetAllergenVerificationAsync(Guid id, bool verified, Guid? verifiedByUserId, CancellationToken cancellationToken = default);
    Task DeleteItemAsync(Guid id, CancellationToken cancellationToken = default);

    Task<MenuIngredientDto> AddIngredientAsync(Guid itemId, UpsertMenuIngredientRequest request, CancellationToken cancellationToken = default);
    Task<MenuIngredientDto> UpdateIngredientAsync(Guid itemId, Guid ingredientId, UpsertMenuIngredientRequest request, CancellationToken cancellationToken = default);
    Task DeleteIngredientAsync(Guid itemId, Guid ingredientId, CancellationToken cancellationToken = default);

    Task<MenuAllergenDto> AddAllergenAsync(Guid itemId, UpsertMenuAllergenRequest request, CancellationToken cancellationToken = default);
    Task<MenuAllergenDto> UpdateAllergenAsync(Guid itemId, Guid allergenId, UpsertMenuAllergenRequest request, CancellationToken cancellationToken = default);
    Task DeleteAllergenAsync(Guid itemId, Guid allergenId, CancellationToken cancellationToken = default);

    Task<MenuAvailabilityDto> AddAvailabilityAsync(Guid itemId, CreateMenuAvailabilityRequest request, CancellationToken cancellationToken = default);
    Task DeleteAvailabilityAsync(Guid itemId, Guid availabilityId, CancellationToken cancellationToken = default);

    Task<PublicMenuDto> GetPublicMenuAsync(QrResolvedTable table, CancellationToken cancellationToken = default);
}
