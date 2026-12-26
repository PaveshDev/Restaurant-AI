using System.Text.Json.Serialization;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Application.Features.Menu;

public sealed record MenuCategoryDto(
    Guid Id,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive);

public sealed record MenuIngredientDto(
    Guid Id,
    string Name,
    bool IsOptional,
    int SortOrder);

public sealed record MenuAllergenDto(
    Guid Id,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] Allergen Allergen,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] AllergenSeverity Severity,
    string? Notes);

public sealed record MenuAvailabilityDto(
    Guid Id,
    Guid? RestaurantBranchId,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    bool IsAvailable);

public sealed record MenuItemDto(
    Guid Id,
    Guid MenuCategoryId,
    string CategoryName,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string? ImageUrl,
    bool IsAvailable,
    int SortOrder,
    IReadOnlyList<MenuIngredientDto> Ingredients,
    IReadOnlyList<MenuAllergenDto> Allergens,
    IReadOnlyList<MenuAvailabilityDto> Availabilities,
    bool AllergenInfoVerified = false,
    DateTime? AllergenVerifiedAtUtc = null);

public sealed record SetAllergenVerificationRequest(bool Verified);

public sealed record CreateMenuCategoryRequest(
    string Name,
    string? Description,
    int SortOrder = 0,
    bool IsActive = true);

public sealed record UpdateMenuCategoryRequest(
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive);

public sealed record CreateMenuItemRequest(
    Guid MenuCategoryId,
    string Name,
    string? Description,
    decimal Price,
    string? ImageUrl = null,
    bool IsAvailable = true,
    int SortOrder = 0);

public sealed record UpdateMenuItemRequest(
    Guid MenuCategoryId,
    string Name,
    string? Description,
    decimal Price,
    string? ImageUrl,
    bool IsAvailable,
    int SortOrder);

public sealed record ToggleMenuItemAvailabilityRequest(bool IsAvailable);

public sealed record UpsertMenuIngredientRequest(
    string Name,
    bool IsOptional = false,
    int SortOrder = 0);

public sealed record UpsertMenuAllergenRequest(
    [property: JsonConverter(typeof(JsonStringEnumConverter))] Allergen Allergen,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] AllergenSeverity Severity,
    string? Notes = null);

public sealed record CreateMenuAvailabilityRequest(
    [property: JsonConverter(typeof(JsonStringEnumConverter))] DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    bool IsAvailable = true,
    Guid? RestaurantBranchId = null);

public sealed record PublicMenuDto(
    string RestaurantName,
    string Currency,
    string AllergenDisclaimer,
    IReadOnlyList<PublicMenuCategoryDto> Categories);

public sealed record PublicMenuCategoryDto(
    Guid Id,
    string Name,
    string? Description,
    int SortOrder,
    IReadOnlyList<PublicMenuItemDto> Items);

public sealed record PublicMenuItemDto(
    Guid Id,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string? ImageUrl,
    IReadOnlyList<PublicMenuIngredientDto> Ingredients,
    IReadOnlyList<PublicMenuAllergenDto> Allergens,
    bool AllergenInfoVerified = false);

public sealed record PublicMenuIngredientDto(string Name, bool IsOptional);

public sealed record PublicMenuAllergenDto(
    [property: JsonConverter(typeof(JsonStringEnumConverter))] Allergen Allergen,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] AllergenSeverity Severity,
    string? Notes);
