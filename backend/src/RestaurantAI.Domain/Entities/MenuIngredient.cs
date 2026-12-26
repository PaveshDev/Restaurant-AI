using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Ingredient entry associated with a menu item.
/// </summary>
public sealed class MenuIngredient : TenantBaseEntity
{
    private MenuIngredient() { }

    public MenuIngredient(
        Guid tenantId,
        Guid menuItemId,
        string name,
        bool isOptional = false,
        int sortOrder = 0)
    {
        SetTenant(tenantId);

        if (menuItemId == Guid.Empty)
            throw new DomainException("MenuItemId is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Ingredient name is required.");

        MenuItemId = menuItemId;
        Name = name.Trim();
        IsOptional = isOptional;
        SortOrder = sortOrder;
    }

    public Guid MenuItemId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public bool IsOptional { get; private set; }
    public int SortOrder { get; private set; }

    public MenuItem? MenuItem { get; private set; }

    public void Update(string name, bool isOptional, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Ingredient name is required.");

        Name = name.Trim();
        IsOptional = isOptional;
        SortOrder = sortOrder;
        MarkUpdated();
    }
}
