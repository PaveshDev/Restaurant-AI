using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Physical restaurant location belonging to a tenant's restaurant brand.
/// </summary>
public sealed class RestaurantBranch : TenantBaseEntity
{
    private RestaurantBranch() { }

    public RestaurantBranch(
        Guid tenantId,
        Guid restaurantId,
        string name,
        string address,
        string city,
        string? phone = null,
        string timeZone = "UTC")
    {
        SetTenant(tenantId);

        if (restaurantId == Guid.Empty)
            throw new DomainException("RestaurantId is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Branch name is required.");
        if (string.IsNullOrWhiteSpace(address))
            throw new DomainException("Branch address is required.");

        RestaurantId = restaurantId;
        Name = name.Trim();
        Address = address.Trim();
        City = city.Trim();
        Phone = phone?.Trim();
        TimeZone = string.IsNullOrWhiteSpace(timeZone) ? "UTC" : timeZone.Trim();
        IsActive = true;
    }

    public Guid RestaurantId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Address { get; private set; } = string.Empty;
    public string City { get; private set; } = string.Empty;
    public string? Phone { get; private set; }
    public string TimeZone { get; private set; } = "UTC";
    public bool IsActive { get; private set; }

    public Restaurant? Restaurant { get; private set; }

    public void Deactivate()
    {
        IsActive = false;
        MarkUpdated();
    }
}
