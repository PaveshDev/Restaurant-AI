namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Persistence abstraction consumed by Application layer handlers and services.
/// </summary>
public interface IApplicationDbContext
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
