using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Repositories;

public sealed class AiUsageLogRepository : IAiUsageLogRepository
{
    private readonly ApplicationDbContext _dbContext;

    public AiUsageLogRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<int> CountRequestsSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken = default) =>
        _dbContext.AIUsageLogs.CountAsync(l => l.CreatedAtUtc >= sinceUtc, cancellationToken);

    public async Task<T> WithAdmissionLockAsync<T>(Guid tenantId, Func<Task<T>> admit, CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        if (_dbContext.Database.IsNpgsql())
        {
            var key = BitConverter.ToInt64(tenantId.ToByteArray());
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({key})", cancellationToken);
        }
        var limit = await _dbContext.Restaurants.Where(x => x.TenantId == tenantId).Select(x => x.AiQuota).FirstOrDefaultAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var month = new DateTime(now.Year,now.Month,1,0,0,0,DateTimeKind.Utc);
        if (limit.HasValue && await _dbContext.AIUsageLogs.CountAsync(x => x.CreatedAtUtc >= month, cancellationToken) >= limit.Value)
            throw new Domain.Exceptions.DomainException("Monthly AI quota reached.");
        var result = await admit();
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<AiUsageSummaryDto> GetSummaryAsync(
        DateTime utcTodayStart,
        int dailyLimit,
        CancellationToken cancellationToken = default)
    {
        var logs = await _dbContext.AIUsageLogs
            .AsNoTracking()
            .Select(l => new
            {
                l.Success,
                l.InputTokens,
                l.OutputTokens,
                l.LatencyMs,
                l.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var total = logs.Count;
        var succeeded = logs.Count(l => l.Success);
        var failed = total - succeeded;
        var inputTokens = logs.Sum(l => (long)l.InputTokens);
        var outputTokens = logs.Sum(l => (long)l.OutputTokens);
        var avgLatency = total == 0 ? 0 : logs.Average(l => l.LatencyMs);
        var todayCount = logs.Count(l => l.CreatedAtUtc >= utcTodayStart);

        return new AiUsageSummaryDto(
            total,
            succeeded,
            failed,
            inputTokens,
            outputTokens,
            Math.Round(avgLatency, 1),
            todayCount,
            dailyLimit);
    }

    public async Task AddAsync(AIUsageLog log, CancellationToken cancellationToken = default) =>
        await _dbContext.AIUsageLogs.AddAsync(log, cancellationToken);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
