using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Authenticated platform user. SuperAdmin accounts have a null TenantId; all other roles belong to a tenant.
/// </summary>
public sealed class User : BaseEntity
{
    private readonly List<RefreshToken> _refreshTokens = [];

    private User() { }

    public User(
        Guid? tenantId,
        string email,
        string passwordHash,
        string firstName,
        string lastName,
        UserRole role,
        string? phoneNumber = null)
    {
        if (role != UserRole.SuperAdmin && (!tenantId.HasValue || tenantId == Guid.Empty))
            throw new DomainException("Non-SuperAdmin users must belong to a valid tenant.");
        if (string.IsNullOrWhiteSpace(email))
            throw new DomainException("Email is required.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Password hash is required.");
        if (string.IsNullOrWhiteSpace(firstName))
            throw new DomainException("First name is required.");

        TenantId = role == UserRole.SuperAdmin ? null : tenantId;
        Email = email.Trim().ToLowerInvariant();
        PasswordHash = passwordHash;
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        Role = role;
        PhoneNumber = phoneNumber?.Trim();
        IsActive = true;
    }

    public Guid? TenantId { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }
    public UserRole Role { get; private set; }
    public bool CashierAccess { get; set; }
    public string? ServiceArea { get; set; }
    public bool IsActive { get; private set; }
    public DateTime? LastLoginAtUtc { get; private set; }

    public Tenant? Tenant { get; private set; }
    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    // Older cashier accounts were stored as RestaurantStaff with a separate flag.
    public UserRole LoginRole() => Role == UserRole.RestaurantStaff && CashierAccess ? UserRole.Cashier : Role;

    public void SetStaffRole(UserRole role)
    {
        if (Role is not (UserRole.RestaurantManager or UserRole.RestaurantStaff or UserRole.Kitchen or UserRole.Cashier) ||
            role is not (UserRole.RestaurantManager or UserRole.RestaurantStaff or UserRole.Kitchen or UserRole.Cashier))
            throw new DomainException("Choose a staff or manager account.");
        Role = role;
    }

    public void SetPassword(string hash, bool invitation)
    {
        PasswordHash = hash;
        if (invitation) IsActive = true;
    }

    public void RecordLogin()
    {
        LastLoginAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }

    public void Deactivate()
    {
        IsActive = false;
        MarkUpdated();
    }
}
