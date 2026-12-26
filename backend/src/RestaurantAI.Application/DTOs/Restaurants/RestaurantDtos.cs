namespace RestaurantAI.Application.DTOs.Restaurants;

public sealed record BranchDto(
    Guid Id,
    string Name,
    string Address,
    string City,
    string? Phone,
    string TimeZone,
    bool IsActive);

public sealed record RestaurantSummaryDto(
    Guid Id,
    Guid TenantId,
    string Name,
    string Slug,
    string? Description,
    string? CuisineType,
    string? LogoUrl,
    string? GoogleReviewUrl,
    string WelcomeDealTitle,
    int WelcomeDealValidDays,
    int BirthdayLeadDays,
    int RewardReminderDaysBeforeExpiry,
    IReadOnlyList<BranchDto> Branches,
    string DefaultCountryCode = "LK");

public sealed record UpdateRestaurantProfileRequest(
    string Name,
    string? Description,
    string? CuisineType,
    string? LogoUrl,
    string? GoogleReviewUrl,
    string? DefaultCountryCode = null);

public sealed record UpdateAutomationDefaultsRequest(
    string WelcomeDealTitle,
    int WelcomeDealValidDays,
    int BirthdayLeadDays,
    int RewardReminderDaysBeforeExpiry);

public sealed record CreateBranchRequest(
    string Name,
    string Address,
    string City,
    string? Phone,
    string TimeZone = "UTC");
