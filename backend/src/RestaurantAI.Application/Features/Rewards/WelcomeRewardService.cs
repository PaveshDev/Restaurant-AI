using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Rewards;

/// <summary>
/// Issues idempotent welcome rewards with cryptographically generated tenant-unique codes.
/// </summary>
public sealed class WelcomeRewardService : IWelcomeRewardService
{
    private const int MaxCollisionRetries = 5;
    private readonly IRewardRepository _rewardRepository;
    private readonly IRewardCodeGenerator _codeGenerator;

    public WelcomeRewardService(IRewardRepository rewardRepository, IRewardCodeGenerator codeGenerator)
    {
        _rewardRepository = rewardRepository;
        _codeGenerator = codeGenerator;
    }

    public async Task<WelcomeRewardResult> IssueOrGetWelcomeOfferAsync(
        Guid tenantId,
        Guid customerId,
        string restaurantSlug,
        string dealTitle,
        int validDays,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        if (validDays < 1)
            throw new DomainException("Welcome deal validity days must be at least 1.");

        var existing = await _rewardRepository.GetLatestByCustomerAndTypeAsync(
            customerId,
            RewardType.WelcomeOffer,
            cancellationToken);

        if (existing is not null)
        {
            return new WelcomeRewardResult(
                existing.Id,
                existing.Code,
                existing.Title,
                existing.RewardType,
                existing.Status,
                existing.IssuedAtUtc,
                existing.ExpiresAtUtc,
                NewlyIssued: false);
        }

        var expiresAtUtc = utcNow.AddDays(validDays);

        for (var attempt = 0; attempt < MaxCollisionRetries; attempt++)
        {
            var code = _codeGenerator.GenerateCode(restaurantSlug);
            if (await _rewardRepository.CodeExistsAsync(code, cancellationToken))
            {
                continue;
            }

            var reward = new CustomerReward(
                tenantId,
                customerId,
                RewardType.WelcomeOffer,
                dealTitle,
                code,
                utcNow,
                expiresAtUtc);

            if (await _rewardRepository.TrySaveUniqueRewardAsync(reward, cancellationToken))
            {
                return new WelcomeRewardResult(
                    reward.Id,
                    reward.Code,
                    reward.Title,
                    reward.RewardType,
                    reward.Status,
                    reward.IssuedAtUtc,
                    reward.ExpiresAtUtc,
                    NewlyIssued: true);
            }
        }

        throw new DomainException("Unable to generate a unique welcome reward code. Please try again.");
    }
}
