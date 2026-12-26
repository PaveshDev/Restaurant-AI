using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Menu;

public static class MenuValidators
{
    public static void ValidateCategory(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Category name is required.");
        if (name.Trim().Length > 100)
            throw new DomainException("Category name must be 100 characters or fewer.");
        if (description is not null && description.Trim().Length > 500)
            throw new DomainException("Category description must be 500 characters or fewer.");
    }

    public static void ValidateItem(
        Guid categoryId,
        string name,
        string? description,
        decimal price,
        string? imageUrl)
    {
        if (categoryId == Guid.Empty)
            throw new DomainException("Menu category ID is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Item name is required.");
        if (name.Trim().Length > 150)
            throw new DomainException("Item name must be 150 characters or fewer.");
        if (description is not null && description.Trim().Length > 1000)
            throw new DomainException("Item description must be 1000 characters or fewer.");
        if (price < 0 || price > 100_000m)
            throw new DomainException("Item price must be between 0 and 100,000.");

        if (!string.IsNullOrWhiteSpace(imageUrl))
        {
            var trimmed = imageUrl.Trim();
            if (trimmed.Length > 512 ||
                !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new DomainException("Image URL must be a valid http or https URL.");
            }
        }
    }

    public static void ValidateIngredient(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Ingredient name is required.");
        if (name.Trim().Length > 100)
            throw new DomainException("Ingredient name must be 100 characters or fewer.");
    }

    public static void ValidateAllergen(Allergen allergen, AllergenSeverity severity, string? notes)
    {
        if (!Enum.IsDefined(allergen))
            throw new DomainException("Invalid allergen value.");
        if (!Enum.IsDefined(severity))
            throw new DomainException("Invalid allergen severity value.");
        if (notes is not null && notes.Trim().Length > 250)
            throw new DomainException("Allergen notes must be 250 characters or fewer.");
    }

    public static void ValidateAvailability(TimeOnly startTime, TimeOnly endTime)
    {
        if (endTime <= startTime)
            throw new DomainException("Availability end time must be after start time.");
    }
}
