using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Repositories;

public sealed class CustomerRepository : ICustomerRepository
{
    private readonly ApplicationDbContext _dbContext;

    public CustomerRepository(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<Customer> Items, int TotalCount)> SearchPagedAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Customers
            .AsNoTracking()
            .Include(c => c.Consents)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(c =>
                c.Name.ToLower().Contains(term) ||
                c.Phone.Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(c => c.LastSeenAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<Customer?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.Customers
            .AsNoTracking()
            .Include(c => c.Consents)
            .Include(c => c.Rewards)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> IsRegisteredAsync(string normalizedPhone, string normalizedEmail, CancellationToken cancellationToken = default) =>
        _dbContext.Customers
            .AnyAsync(c => c.Phone == normalizedPhone || c.Email == normalizedEmail, cancellationToken);

    // QR sessions identify a device. Only a settled, non-refunded seating is a visit.
    public async Task<ILookup<Guid, CustomerVisitDto>> PaidVisitsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        var rows = await (from order in _dbContext.Orders
            join branch in _dbContext.RestaurantBranches on order.BranchId equals branch.Id
            where order.CustomerId.HasValue && ids.Contains(order.CustomerId.Value) &&
                  order.PaidUtc != null && order.RefundedUtc == null
            select new { Customer = order.CustomerId.Value, Visit = order.SeatingId ?? order.Id,
                order.BranchId, branch.Name, order.TableId, order.TableLabel, At = order.PaidUtc.Value })
            .ToListAsync(cancellationToken);
        return rows.OrderByDescending(x => x.At).DistinctBy(x => (x.Customer, x.Visit))
            .ToLookup(x => x.Customer, x => new CustomerVisitDto(x.Visit, x.BranchId, x.Name, x.TableId, x.TableLabel, x.At));
    }

    public void AddSignupCredit(Customer customer, int bonus)
    {
        var member = new LoyaltyAccount(customer);
        _dbContext.Add(member);
        _dbContext.Add(member.Post(bonus, "Signup", customer.Id, Guid.Empty, "New member"));
    }

    public async Task AddCustomerAsync(Customer customer, CancellationToken cancellationToken = default) =>
        await _dbContext.Customers.AddAsync(customer, cancellationToken);

    public async Task AddConsentsAsync(IEnumerable<CustomerConsent> consents, CancellationToken cancellationToken = default) =>
        await _dbContext.CustomerConsents.AddRangeAsync(consents, cancellationToken);

    public async Task AddVisitAsync(CustomerVisit visit, CancellationToken cancellationToken = default) =>
        await _dbContext.CustomerVisits.AddAsync(visit, cancellationToken);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
