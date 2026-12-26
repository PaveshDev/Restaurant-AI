using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Application.Features.Rewards;

public sealed record WelcomeRewardResult(
    Guid RewardId,
    string Code,
    string Title,
    RewardType RewardType,
    RewardStatus Status,
    DateTime IssuedAtUtc,
    DateTime ExpiresAtUtc,
    bool NewlyIssued);
