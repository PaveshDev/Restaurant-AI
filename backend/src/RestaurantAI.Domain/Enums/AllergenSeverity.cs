namespace RestaurantAI.Domain.Enums;

/// <summary>
/// Indicates whether an allergen is directly present or a cross-contact risk.
/// </summary>
public enum AllergenSeverity
{
    Contains = 1,
    MayContain = 2
}
