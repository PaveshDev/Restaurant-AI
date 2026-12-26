using RestaurantAI.Domain.Entities;
using RestaurantAI.Application.Features.Customers;

namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Tenant-scoped persistence operations for customers, consent logs, and table visits.
/// </summary>
public interface ICustomerRepository
{
    Task<(IReadOnlyList<Customer> Items, int TotalCount)> SearchPagedAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Customer?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsRegisteredAsync(string normalizedPhone, string normalizedEmail, CancellationToken cancellationToken = default);
    Task<ILookup<Guid, CustomerVisitDto>> PaidVisitsAsync(Guid[] ids, CancellationToken cancellationToken);
    void AddSignupCredit(Customer customer, int bonus);
    Task AddCustomerAsync(Customer customer, CancellationToken cancellationToken = default);
    Task AddConsentsAsync(IEnumerable<CustomerConsent> consents, CancellationToken cancellationToken = default);
    Task AddVisitAsync(CustomerVisit visit, CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
