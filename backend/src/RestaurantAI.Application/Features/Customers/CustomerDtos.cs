using System.Text.Json.Serialization;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Application.Features.Customers;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record CustomerListItemDto(
    Guid Id,
    string Name,
    string Phone,
    string? Email,
    DateOnly? Birthday,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] CustomerSource Source,
    DateTime FirstSeenAtUtc,
    DateTime LastSeenAtUtc,
    int VisitCount,
    bool HasMarketingSmsConsent,
    bool HasMarketingEmailConsent);

public sealed record CustomerConsentDto(
    Guid Id,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] ConsentType ConsentType,
    bool Granted,
    DateTime ConsentedAtUtc,
    string ConsentTextVersion,
    string ConsentTextShown,
    string Source);

public sealed record CustomerVisitDto(
    Guid Id,
    Guid RestaurantBranchId,
    string BranchName,
    Guid? RestaurantTableId,
    string? TableLabel,
    DateTime VisitedAtUtc);

public sealed record CustomerRewardDto(
    Guid Id,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] RewardType RewardType,
    string Title,
    string Code,
    DateTime IssuedAtUtc,
    DateTime ExpiresAtUtc,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] RewardStatus Status,
    DateTime? RedeemedAtUtc);

public sealed record CustomerDetailDto(
    Guid Id,
    string Name,
    string Phone,
    string? Email,
    DateOnly? Birthday,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] CustomerSource Source,
    DateTime FirstSeenAtUtc,
    DateTime LastSeenAtUtc,
    IReadOnlyList<CustomerConsentDto> Consents,
    IReadOnlyList<CustomerVisitDto> Visits,
    IReadOnlyList<CustomerRewardDto> Rewards);
