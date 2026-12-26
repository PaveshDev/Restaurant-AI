using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Tenant-scoped diner profile captured via QR table entry or future channels.
/// </summary>
public sealed class Customer : TenantBaseEntity
{
    private readonly List<CustomerConsent> _consents = [];
    private readonly List<CustomerVisit> _visits = [];
    private readonly List<CustomerReward> _rewards = [];

    private Customer() { }

    public Customer(
        Guid tenantId,
        string name,
        string normalizedPhone,
        string? email,
        DateOnly? birthday,
        CustomerSource source,
        DateTime seenAtUtc)
    {
        SetTenant(tenantId);

        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Customer name is required.");
        if (string.IsNullOrWhiteSpace(normalizedPhone))
            throw new DomainException("Customer phone is required.");

        Name = name.Trim();
        Phone = normalizedPhone.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        Birthday = birthday;
        Source = source;
        FirstSeenAtUtc = seenAtUtc;
        LastSeenAtUtc = seenAtUtc;
    }

    public string Name { get; private set; } = string.Empty;
    public string Phone { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public DateOnly? Birthday { get; private set; }
    public CustomerSource Source { get; private set; }
    public DateTime FirstSeenAtUtc { get; private set; }
    public DateTime LastSeenAtUtc { get; private set; }

    public IReadOnlyCollection<CustomerConsent> Consents => _consents.AsReadOnly();
    public IReadOnlyCollection<CustomerVisit> Visits => _visits.AsReadOnly();
    public IReadOnlyCollection<CustomerReward> Rewards => _rewards.AsReadOnly();

    public void UpdateProfile(string name, string? email, DateOnly? birthday, DateTime seenAtUtc)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Customer name is required.");

        Name = name.Trim();
        if (!string.IsNullOrWhiteSpace(email))
        {
            Email = email.Trim().ToLowerInvariant();
        }
        if (birthday.HasValue)
        {
            Birthday = birthday.Value;
        }
        LastSeenAtUtc = seenAtUtc > LastSeenAtUtc ? seenAtUtc : LastSeenAtUtc;
        MarkUpdated();
    }

    public bool Anonymised { get; private set; }
    public void Anonymise()
    {
        Name = "Deleted customer";
        Phone = "X" + LoyaltyAccount.Token()[..18];
        Birthday = null;
        Email = null;
        Anonymised = true;
    }

    public void RecordVisit(DateTime visitedAtUtc)
    {
        if (visitedAtUtc > LastSeenAtUtc)
        {
            LastSeenAtUtc = visitedAtUtc;
            MarkUpdated();
        }
    }
}
