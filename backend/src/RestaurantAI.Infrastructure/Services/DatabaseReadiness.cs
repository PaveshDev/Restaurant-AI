using Microsoft.EntityFrameworkCore;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Services;

public sealed class DatabaseReadiness(ApplicationDbContext db)
{
    public async Task<bool> Check(CancellationToken ct)
    {
        try
        {
            await db.Set<LoyaltyAccount>().AsNoTracking().Select(x => x.Id).Take(1).ToListAsync(ct);
            return true;
        }
        catch (Exception ex) when (ex is System.Data.Common.DbException or TimeoutException)
        {
            return false;
        }
    }
}
