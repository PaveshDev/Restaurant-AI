using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Repositories;

/// <summary>
/// Resolves active restaurant table and tenant metadata strictly from a high-entropy QR token.
/// Uses IgnoreQueryFilters solely for the initial token-to-tenant lookup.
/// </summary>
public sealed class QrTenantResolver : IQrTenantResolver
{
    private readonly ApplicationDbContext _dbContext;

    public QrTenantResolver(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<QrResolvedTable?> ResolveByTokenAsync(string qrToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(qrToken))
            return null;

        var trimmedToken = qrToken.Trim();

        return await _dbContext.RestaurantTables
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.QrToken == trimmedToken && t.IsActive)
            .Join(
                _dbContext.Restaurants.IgnoreQueryFilters().AsNoTracking().Where(r => r.IsActive),
                t => t.RestaurantId,
                r => r.Id,
                (t, r) => new { Table = t, Restaurant = r })
            .Join(
                _dbContext.RestaurantBranches.IgnoreQueryFilters().AsNoTracking().Where(b => b.IsActive),
                tr => tr.Table.RestaurantBranchId,
                b => b.Id,
                (tr, b) => new { tr.Table, tr.Restaurant, Branch = b })
            .Join(
                _dbContext.Tenants.AsNoTracking().Where(tn => tn.Status == TenantStatus.Trial || tn.Status == TenantStatus.Active),
                trb => trb.Table.TenantId,
                tn => tn.Id,
                (trb, _) => new QrResolvedTable(
                    trb.Table.TenantId,
                    trb.Restaurant.Id,
                    trb.Branch.Id,
                    trb.Table.Id,
                    trb.Table.Label,
                    trb.Restaurant.Name,
                    trb.Restaurant.Slug,
                    trb.Restaurant.Description,
                    trb.Restaurant.CuisineType,
                    trb.Restaurant.LogoUrl,
                    trb.Restaurant.WelcomeDealTitle,
                    trb.Restaurant.WelcomeDealValidDays,
                    trb.Restaurant.Currency,
                    trb.Branch.TimeZone,
                    trb.Restaurant.DefaultCountryCode,
                    trb.Restaurant.AiAssistantEnabled,
                    trb.Restaurant.AiGreeting, trb.Restaurant.RequirePhoneVerification, trb.Restaurant.SignupBonus))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
