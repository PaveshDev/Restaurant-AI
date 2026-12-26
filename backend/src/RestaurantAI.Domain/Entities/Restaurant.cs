using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Tenant-owned restaurant brand configuration, QR deal settings, and automation defaults.
/// </summary>
public sealed partial class Restaurant : TenantBaseEntity
{
    private readonly List<RestaurantBranch> _branches = [];

    private Restaurant() { }

    public Restaurant(
        Guid tenantId,
        string name,
        string slug,
        string? cuisineType = null,
        string? googleReviewUrl = null)
    {
        SetTenant(tenantId);

        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Restaurant name is required.");
        if (string.IsNullOrWhiteSpace(slug))
            throw new DomainException("Restaurant slug is required.");

        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        CuisineType = cuisineType?.Trim();
        GoogleReviewUrl = ReviewLink(googleReviewUrl);
        WelcomeDealTitle = "Free Appetizer on Your Next Visit";
        WelcomeDealValidDays = 14;
        BirthdayLeadDays = 7;
        RewardReminderDaysBeforeExpiry = 7;
        Currency = "LKR";
        DefaultCountryCode = "LK";
        AiAssistantEnabled = true;
        DailyAiMessageLimit = 200;
        IsActive = true;
    }

    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string? CuisineType { get; private set; }
    public string? LogoUrl { get; private set; }
    public string? GoogleReviewUrl { get; private set; }
    public string Currency { get; private set; } = "LKR";
    public string DefaultCountryCode { get; private set; } = "LK";
    public bool AiAssistantEnabled { get; private set; } = true;
    public string? AiGreeting { get; private set; }
    public int DailyAiMessageLimit { get; private set; } = 200;

    /// <summary>
    /// Configurable pre-menu QR capture offer (e.g. "Free Appetizer on Your Next Visit").
    /// </summary>
    public string WelcomeDealTitle { get; private set; } = string.Empty;
    public int WelcomeDealValidDays { get; private set; }
    public int BirthdayLeadDays { get; private set; }
    public int RewardReminderDaysBeforeExpiry { get; private set; }
    public bool IsActive { get; private set; }

    public Tenant? Tenant { get; private set; }
    public IReadOnlyCollection<RestaurantBranch> Branches => _branches.AsReadOnly();

    public void UpdateProfile(
        string name,
        string? description,
        string? cuisineType,
        string? logoUrl,
        string? googleReviewUrl,
        string? defaultCountryCode = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Restaurant name is required.");

        Name = name.Trim();
        Description = description?.Trim();
        CuisineType = cuisineType?.Trim();
        LogoUrl = logoUrl?.Trim();
        GoogleReviewUrl = ReviewLink(googleReviewUrl);

        if (!string.IsNullOrWhiteSpace(defaultCountryCode))
        {
            UpdateDefaultCountryCode(defaultCountryCode);
        }
        else
        {
            MarkUpdated();
        }
    }

    public static string? ReviewLink(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.UserInfo.Length != 0 || !uri.IsDefaultPort || value.Length > 500 ||
            !(uri.Host is "google.com" or "g.page" or "maps.app.goo.gl" || uri.Host.EndsWith(".google.com", StringComparison.Ordinal)))
            throw new DomainException("Enter an HTTPS Google review link.");
        return uri.AbsoluteUri;
    }

    public void UpdateDefaultCountryCode(string countryCode)
    {
        if (string.IsNullOrWhiteSpace(countryCode))
            throw new DomainException("Default country code is required.");

        var normalized = countryCode.Trim().ToUpperInvariant();
        if (normalized.Length < 2 || normalized.Length > 8)
            throw new DomainException("Default country code must be an ISO region code (e.g. LK, GB, IN) or calling prefix.");

        DefaultCountryCode = normalized;
        MarkUpdated();
    }

    public void UpdateAutomationDefaults(
        string welcomeDealTitle,
        int welcomeDealValidDays,
        int birthdayLeadDays,
        int rewardReminderDaysBeforeExpiry)
    {
        if (string.IsNullOrWhiteSpace(welcomeDealTitle))
            throw new DomainException("Welcome deal title is required.");
        if (welcomeDealValidDays < 1)
            throw new DomainException("Welcome deal validity must be at least 1 day.");
        if (birthdayLeadDays < 0 || rewardReminderDaysBeforeExpiry < 0)
            throw new DomainException("Lead/reminder days cannot be negative.");

        WelcomeDealTitle = welcomeDealTitle.Trim();
        WelcomeDealValidDays = welcomeDealValidDays;
        BirthdayLeadDays = birthdayLeadDays;
        RewardReminderDaysBeforeExpiry = rewardReminderDaysBeforeExpiry;
        MarkUpdated();
    }

    public void UpdateAiSettings(bool aiAssistantEnabled, string? aiGreeting, int? dailyAiMessageLimit = null)
    {
        if (aiGreeting is not null && aiGreeting.Trim().Length > 300)
            throw new DomainException("AI greeting must be 300 characters or fewer.");
        if (dailyAiMessageLimit.HasValue && dailyAiMessageLimit.Value < 1)
            throw new DomainException("Daily AI message limit must be at least 1.");

        AiAssistantEnabled = aiAssistantEnabled;
        AiGreeting = string.IsNullOrWhiteSpace(aiGreeting) ? null : aiGreeting.Trim();
        if (dailyAiMessageLimit.HasValue)
        {
            DailyAiMessageLimit = dailyAiMessageLimit.Value;
        }
        MarkUpdated();
    }
}
