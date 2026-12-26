using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Immutable per-channel consent audit entry. Changes append new rows rather than overwriting history.
/// </summary>
public sealed class CustomerConsent : TenantBaseEntity
{
    private CustomerConsent() { }

    public CustomerConsent(
        Guid tenantId,
        Guid customerId,
        ConsentType consentType,
        bool granted,
        DateTime consentedAtUtc,
        string consentTextVersion,
        string consentTextShown,
        string source,
        string? ipAddress)
    {
        SetTenant(tenantId);

        if (customerId == Guid.Empty)
            throw new DomainException("CustomerId is required.");
        if (string.IsNullOrWhiteSpace(consentTextVersion))
            throw new DomainException("Consent text version is required.");
        if (string.IsNullOrWhiteSpace(consentTextShown))
            throw new DomainException("Consent text shown is required.");
        if (string.IsNullOrWhiteSpace(source))
            throw new DomainException("Consent source is required.");

        CustomerId = customerId;
        ConsentType = consentType;
        Granted = granted;
        ConsentedAtUtc = consentedAtUtc;
        ConsentTextVersion = consentTextVersion.Trim();
        ConsentTextShown = consentTextShown.Trim();
        Source = source.Trim();
        IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim();
    }

    public Guid CustomerId { get; private set; }
    public ConsentType ConsentType { get; private set; }
    public bool Granted { get; private set; }
    public DateTime ConsentedAtUtc { get; private set; }
    public string ConsentTextVersion { get; private set; } = string.Empty;
    public string ConsentTextShown { get; private set; } = string.Empty;
    public string Source { get; private set; } = string.Empty;
    public string? IpAddress { get; private set; }

    public Customer? Customer { get; private set; }
}
