using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Application.Interfaces;

public interface IAiUsageLogRepository
{
    Task<T> WithAdmissionLockAsync<T>(Guid tenantId, Func<Task<T>> admit, CancellationToken cancellationToken);
    Task<int> CountRequestsSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken = default);
    Task<AiUsageSummaryDto> GetSummaryAsync(DateTime utcTodayStart, int dailyLimit, CancellationToken cancellationToken = default);
    Task AddAsync(AIUsageLog log, CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
