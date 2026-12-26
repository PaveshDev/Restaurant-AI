using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Dish or beverage item on a restaurant's digital menu.
/// </summary>
public sealed class MenuItem : TenantBaseEntity
{
    private readonly List<MenuIngredient> _ingredients = [];
    private readonly List<MenuAllergen> _allergens = [];
    private readonly List<MenuAvailability> _availabilities = [];

    private MenuItem() { }

    public MenuItem(
        Guid tenantId,
        Guid restaurantId,
        Guid menuCategoryId,
        string name,
        decimal price,
        string currency,
        string? description = null,
        string? imageUrl = null,
        bool isAvailable = true,
        int sortOrder = 0)
    {
        SetTenant(tenantId);

        if (restaurantId == Guid.Empty)
            throw new DomainException("RestaurantId is required.");
        if (menuCategoryId == Guid.Empty)
            throw new DomainException("MenuCategoryId is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Menu item name is required.");
        if (price < 0)
            throw new DomainException("Menu item price cannot be negative.");
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            throw new DomainException("Currency must be a 3-letter ISO code.");

        RestaurantId = restaurantId;
        MenuCategoryId = menuCategoryId;
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Price = decimal.Round(price, 2, MidpointRounding.AwayFromZero);
        Currency = currency.Trim().ToUpperInvariant();
        ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();
        IsAvailable = isAvailable;
        SortOrder = sortOrder;
        AllergenInfoVerified = false;
    }

    public Guid RestaurantId { get; private set; }
    public Guid MenuCategoryId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public decimal Price { get; private set; }
    public string Currency { get; private set; } = "LKR";
    public string? ImageUrl { get; private set; }
    public bool IsAvailable { get; private set; }
    public int SortOrder { get; private set; }
    public bool AllergenInfoVerified { get; private set; }
    public DateTime? AllergenVerifiedAtUtc { get; private set; }
    public Guid? AllergenVerifiedByUserId { get; private set; }

    public Restaurant? Restaurant { get; private set; }
    public MenuCategory? Category { get; private set; }
    public IReadOnlyCollection<MenuIngredient> Ingredients => _ingredients.AsReadOnly();
    public IReadOnlyCollection<MenuAllergen> Allergens => _allergens.AsReadOnly();
    public IReadOnlyCollection<MenuAvailability> Availabilities => _availabilities.AsReadOnly();

    public void Update(
        Guid menuCategoryId,
        string name,
        string? description,
        decimal price,
        string currency,
        string? imageUrl,
        bool isAvailable,
        int sortOrder)
    {
        if (menuCategoryId == Guid.Empty)
            throw new DomainException("MenuCategoryId is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Menu item name is required.");
        if (price < 0)
            throw new DomainException("Menu item price cannot be negative.");
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            throw new DomainException("Currency must be a 3-letter ISO code.");

        MenuCategoryId = menuCategoryId;
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Price = decimal.Round(price, 2, MidpointRounding.AwayFromZero);
        Currency = currency.Trim().ToUpperInvariant();
        ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();
        IsAvailable = isAvailable;
        SortOrder = sortOrder;
        MarkUpdated();
    }

    public void SetAvailability(bool isAvailable)
    {
        IsAvailable = isAvailable;
        MarkUpdated();
    }

    public void SetAllergenVerification(bool verified, Guid? verifiedByUserId, DateTime utcNow)
    {
        AllergenInfoVerified = verified;
        if (verified)
        {
            AllergenVerifiedAtUtc = utcNow;
            AllergenVerifiedByUserId = verifiedByUserId;
        }
        else
        {
            AllergenVerifiedAtUtc = null;
            AllergenVerifiedByUserId = null;
        }
        MarkUpdated();
    }
}
