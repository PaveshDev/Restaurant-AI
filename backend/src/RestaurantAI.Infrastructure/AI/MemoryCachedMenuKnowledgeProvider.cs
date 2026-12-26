using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.AI;

/// <summary>
/// Builds and short-term caches tenant-scoped menu and knowledge snapshots for AI menu chat.
/// </summary>
public sealed class MemoryCachedMenuKnowledgeProvider : IMenuKnowledgeProvider
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(2);
    private static readonly ConcurrentDictionary<Guid, int> _tenantVersions = new();

    private readonly ApplicationDbContext _dbContext;
    private readonly IMemoryCache _cache;

    public MemoryCachedMenuKnowledgeProvider(ApplicationDbContext dbContext, IMemoryCache cache)
    {
        _dbContext = dbContext;
        _cache = cache;
    }

    public async Task<MenuKnowledgeSnapshotDto> GetSnapshotAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid branchId,
        CancellationToken cancellationToken = default)
    {
        var version = _tenantVersions.GetOrAdd(tenantId, 0);
        var cacheKey = $"menu-knowledge:{tenantId}:{branchId}:{version}";

        if (_cache.TryGetValue(cacheKey, out MenuKnowledgeSnapshotDto? cached) && cached is not null)
        {
            return cached;
        }

        var restaurant = await _dbContext.Restaurants
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == restaurantId, cancellationToken)
            ?? throw new NotFoundException("Restaurant not found for current tenant.");

        var branchTimeZone = await _dbContext.RestaurantBranches
            .AsNoTracking()
            .Where(b => b.Id == branchId)
            .Select(b => b.TimeZone)
            .FirstOrDefaultAsync(cancellationToken) ?? "UTC";

        var categories = await _dbContext.MenuCategories
            .AsNoTracking()
            .Where(c => c.RestaurantId == restaurantId && c.IsActive)
            .Include(c => c.Items)
                .ThenInclude(i => i.Ingredients)
            .Include(c => c.Items)
                .ThenInclude(i => i.Allergens)
            .Include(c => c.Items)
                .ThenInclude(i => i.Availabilities)
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

        var localNow = GetBranchLocalDateTime(branchTimeZone);
        var currentDay = localNow.DayOfWeek;
        var currentTime = TimeOnly.FromDateTime(localNow);

        var items = categories
            .SelectMany(c => c.Items
                .OrderBy(i => i.SortOrder)
                .ThenBy(i => i.Name)
                .Select(i => new MenuKnowledgeItemDto(
                    i.Id,
                    c.Id,
                    c.Name,
                    i.Name,
                    i.Description,
                    i.Price,
                    i.Currency,
                    i.ImageUrl,
                    i.IsAvailable && IsAvailableInWindow(i, branchId, currentDay, currentTime),
                    i.AllergenInfoVerified,
                    i.Ingredients
                        .OrderBy(ing => ing.SortOrder)
                        .ThenBy(ing => ing.Name)
                        .Select(ing => new MenuKnowledgeIngredientDto(ing.Name, ing.IsOptional))
                        .ToList(),
                    i.Allergens
                        .OrderBy(a => a.Allergen)
                        .Select(a => new MenuKnowledgeAllergenDto(a.Allergen, a.Severity, a.Notes))
                        .ToList())))
            .ToList();

        var notes = await _dbContext.RestaurantKnowledges
            .AsNoTracking()
            .Where(k => k.RestaurantId == restaurantId && k.IsActive)
            .OrderBy(k => k.Title)
            .Select(k => new MenuKnowledgeNoteDto(k.Id, k.Title, k.Content))
            .ToListAsync(cancellationToken);

        var snapshot = new MenuKnowledgeSnapshotDto(
            tenantId,
            restaurant.Id,
            restaurant.Name,
            restaurant.Currency,
            restaurant.AiAssistantEnabled,
            restaurant.AiGreeting,
            restaurant.DailyAiMessageLimit,
            items,
            notes,
            DateTime.UtcNow);

        _cache.Set(cacheKey, snapshot, CacheTtl);
        return snapshot;
    }

    public void InvalidateTenant(Guid tenantId)
    {
        _tenantVersions.AddOrUpdate(tenantId, 1, (_, v) => v + 1);
    }

    private static bool IsAvailableInWindow(MenuItem item, Guid branchId, DayOfWeek currentDay, TimeOnly currentTime)
    {
        var branchWindows = item.Availabilities
            .Where(a => a.RestaurantBranchId == null || a.RestaurantBranchId == branchId)
            .ToList();

        if (branchWindows.Count == 0)
            return true;

        return branchWindows.Any(w =>
            w.IsAvailable &&
            w.DayOfWeek == currentDay &&
            currentTime >= w.StartTime &&
            currentTime <= w.EndTime);
    }

    private static DateTime GetBranchLocalDateTime(string branchTimeZone)
    {
        var utcNow = DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(branchTimeZone))
            return utcNow;

        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(branchTimeZone);
            return TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
        }
        catch (TimeZoneNotFoundException)
        {
            return utcNow;
        }
        catch (InvalidTimeZoneException)
        {
            return utcNow;
        }
    }
}
