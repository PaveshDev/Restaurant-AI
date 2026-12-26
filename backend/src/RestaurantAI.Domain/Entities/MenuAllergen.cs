using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Allergen declaration (contains vs. may contain) attached to a menu item.
/// </summary>
public sealed class MenuAllergen : TenantBaseEntity
{
    private MenuAllergen() { }

    public MenuAllergen(
        Guid tenantId,
        Guid menuItemId,
        Allergen allergen,
        AllergenSeverity severity,
        string? notes = null)
    {
        SetTenant(tenantId);

        if (menuItemId == Guid.Empty)
            throw new DomainException("MenuItemId is required.");

        MenuItemId = menuItemId;
        Allergen = allergen;
        Severity = severity;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public Guid MenuItemId { get; private set; }
    public Allergen Allergen { get; private set; }
    public AllergenSeverity Severity { get; private set; }
    public string? Notes { get; private set; }

    public MenuItem? MenuItem { get; private set; }

    public void Update(AllergenSeverity severity, string? notes)
    {
        Severity = severity;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        MarkUpdated();
    }
}
