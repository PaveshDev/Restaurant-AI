namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Resolves tenant and restaurant context server-side from an active QR token.
/// </summary>
public interface IQrTenantResolver
{
    Task<QrResolvedTable?> ResolveByTokenAsync(string qrToken, CancellationToken cancellationToken = default);
}

public sealed record QrResolvedTable(
    Guid TenantId,
    Guid RestaurantId,
    Guid BranchId,
    Guid TableId,
    string TableLabel,
    string RestaurantName,
    string RestaurantSlug,
    string? Description,
    string? CuisineType,
    string? LogoUrl,
    string WelcomeDealTitle,
    int WelcomeDealValidDays,
    string Currency,
    string BranchTimeZone,
    string DefaultCountryCode = "LK",
    bool AiAssistantEnabled = true,
    string? AiGreeting = null,
    bool RequirePhoneVerification = false, int SignupBonus = 0);
