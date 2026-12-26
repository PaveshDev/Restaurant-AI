using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Kitchen, allergen, or policy note authored by restaurant staff and surfaced to the AI menu assistant.
/// </summary>
public sealed class RestaurantKnowledge : TenantBaseEntity
{
    private RestaurantKnowledge() { }

    public RestaurantKnowledge(
        Guid tenantId,
        Guid restaurantId,
        string title,
        string content,
        bool isActive = true)
    {
        SetTenant(tenantId);

        if (restaurantId == Guid.Empty)
            throw new DomainException("RestaurantId is required.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Knowledge note title is required.");
        if (string.IsNullOrWhiteSpace(content))
            throw new DomainException("Knowledge note content is required.");

        RestaurantId = restaurantId;
        Title = title.Trim();
        Content = content.Trim();
        IsActive = isActive;
    }

    public Guid RestaurantId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Content { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public Restaurant? Restaurant { get; private set; }

    public void Update(string title, string content, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Knowledge note title is required.");
        if (string.IsNullOrWhiteSpace(content))
            throw new DomainException("Knowledge note content is required.");

        Title = title.Trim();
        Content = content.Trim();
        IsActive = isActive;
        MarkUpdated();
    }
}
