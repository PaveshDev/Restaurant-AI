using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Top-level SaaS isolation boundary representing an enrolled restaurant business.
/// </summary>
public sealed class Tenant : BaseEntity
{
    private readonly List<Restaurant> _restaurants = [];
    private readonly List<Subscription> _subscriptions = [];
    private readonly List<User> _users = [];

    private Tenant() { }

    public Tenant(string name, string slug, string contactEmail, string? contactPhone = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Tenant name is required.");
        if (string.IsNullOrWhiteSpace(slug))
            throw new DomainException("Tenant slug is required.");
        if (string.IsNullOrWhiteSpace(contactEmail))
            throw new DomainException("Tenant contact email is required.");

        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        ContactEmail = contactEmail.Trim().ToLowerInvariant();
        ContactPhone = contactPhone?.Trim();
        Status = TenantStatus.Trial;
    }

    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string ContactEmail { get; private set; } = string.Empty;
    public string? ContactPhone { get; private set; }
    public TenantStatus Status { get; private set; }

    public IReadOnlyCollection<Restaurant> Restaurants => _restaurants.AsReadOnly();
    public IReadOnlyCollection<Subscription> Subscriptions => _subscriptions.AsReadOnly();
    public IReadOnlyCollection<User> Users => _users.AsReadOnly();

    public void UpdateStatus(TenantStatus status)
    {
        Status = status;
        MarkUpdated();
    }
}
