using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Physical dining table with an unguessable high-entropy QR token for customer entry.
/// </summary>
public sealed class RestaurantTable : TenantBaseEntity
{
    private RestaurantTable() { }

    public RestaurantTable(
        Guid tenantId,
        Guid restaurantId,
        Guid restaurantBranchId,
        string label,
        string qrToken,
        bool isActive = true)
    {
        SetTenant(tenantId);

        if (restaurantId == Guid.Empty)
            throw new DomainException("RestaurantId is required.");
        if (restaurantBranchId == Guid.Empty)
            throw new DomainException("RestaurantBranchId is required.");
        if (string.IsNullOrWhiteSpace(label))
            throw new DomainException("Table label is required.");
        if (string.IsNullOrWhiteSpace(qrToken) || qrToken.Trim().Length < 16)
            throw new DomainException("QR token must be a high-entropy string.");

        RestaurantId = restaurantId;
        RestaurantBranchId = restaurantBranchId;
        Label = label.Trim();
        ServiceArea = Areas.FirstOrDefault(a => Label.StartsWith(a + " ", StringComparison.OrdinalIgnoreCase));
        QrToken = qrToken.Trim();
        IsActive = isActive;
    }

    public Guid RestaurantId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public string Label { get; private set; } = string.Empty;
    public string? ServiceArea { get; private set; }
    public static readonly string[] Areas = ["Dining", "Garden", "Terrace", "Window"];
    public string QrToken { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public Restaurant? Restaurant { get; private set; }
    public RestaurantBranch? Branch { get; private set; }

    public void Update(string label, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new DomainException("Table label is required.");

        Label = label.Trim();
        ServiceArea = Areas.FirstOrDefault(a => Label.StartsWith(a + " ", StringComparison.OrdinalIgnoreCase));
        IsActive = isActive;
        MarkUpdated();
    }

    public void RotateQrToken(string newQrToken)
    {
        if (string.IsNullOrWhiteSpace(newQrToken) || newQrToken.Trim().Length < 16)
            throw new DomainException("QR token must be a high-entropy string.");

        QrToken = newQrToken.Trim();
        MarkUpdated();
    }
}
