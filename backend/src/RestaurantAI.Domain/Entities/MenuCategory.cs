using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Ordered menu section belonging to a restaurant.
/// </summary>
public sealed class MenuCategory : TenantBaseEntity
{
    private readonly List<MenuItem> _items = [];

    private MenuCategory() { }

    public MenuCategory(
        Guid tenantId,
        Guid restaurantId,
        string name,
        string? description = null,
        int sortOrder = 0,
        bool isActive = true)
    {
        SetTenant(tenantId);

        if (restaurantId == Guid.Empty)
            throw new DomainException("RestaurantId is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Category name is required.");

        RestaurantId = restaurantId;
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SortOrder = sortOrder;
        IsActive = isActive;
    }

    public Guid RestaurantId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }

    public Restaurant? Restaurant { get; private set; }
    public IReadOnlyCollection<MenuItem> Items => _items.AsReadOnly();

    public void Update(string name, string? description, int sortOrder, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Category name is required.");

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SortOrder = sortOrder;
        IsActive = isActive;
        MarkUpdated();
    }
}
