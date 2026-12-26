using System.Text.Json.Serialization;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Application.Features.Customers;

public static class ConsentTexts
{
    public const string Version = "v1.0";

    public const string MarketingSmsText =
        "Yes, send me occasional SMS offers, birthday treats, and restaurant updates. Message & data rates may apply. Reply STOP to opt out.";

    public const string MarketingEmailText =
        "Yes, send me email offers, seasonal menu news, and birthday rewards. Unsubscribe anytime.";

    public const string TransactionalText =
        "By claiming this offer, you agree that we store your contact details to issue and display your welcome reward code.";
}

public sealed record PublicScanInfoDto(
    string RestaurantName,
    string RestaurantSlug,
    string? Description,
    string? CuisineType,
    string? LogoUrl,
    string WelcomeDealTitle,
    int WelcomeDealValidDays,
    string TableLabel,
    string ConsentTextVersion,
    string MarketingSmsConsentText,
    string MarketingEmailConsentText,
    string PrivacyNoticeText,
    bool AiAssistantEnabled = true,
    string? AiGreeting = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RequirePhoneVerification = false);

public sealed record PublicSignupRequest(
    string Name,
    string Phone,
    string Email,
    DateOnly Birthday,
    bool MarketingSmsOptIn = false,
    bool MarketingEmailOptIn = false,
    string? VerificationCode = null);

public sealed record PublicSignupResponse(
    bool RewardIssued,
    bool AlreadyClaimed,
    string Message,
    string RewardCode,
    string RewardTitle,
    DateTime IssuedAtUtc,
    DateTime ExpiresAtUtc,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] RewardStatus Status)
{
    public int SignupPoints { get; init; }
    public string? PairCode { get; init; }
    [JsonIgnore] public Guid VisitId { get; init; }
}
