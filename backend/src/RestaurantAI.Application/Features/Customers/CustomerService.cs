using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Customers;

/// <summary>
/// Staff-facing tenant-scoped customer directory and profile history queries.
/// </summary>
public sealed class CustomerService : ICustomerService
{
    private readonly ICustomerRepository _customerRepository;
    private readonly ITenantContext _tenantContext;

    public CustomerService(ICustomerRepository customerRepository, ITenantContext tenantContext)
    {
        _customerRepository = customerRepository;
        _tenantContext = tenantContext;
    }

    public async Task<PagedResult<CustomerListItemDto>> SearchPagedAsync(
        string? search,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!_tenantContext.TenantId.HasValue)
            throw new TenantAccessException("Active tenant context is required.");

        var normalizedPage = page < 1 ? 1 : page;
        var normalizedSize = Math.Clamp(pageSize, 1, 100);

        var (items, totalCount) = await _customerRepository.SearchPagedAsync(
            search?.Trim(),
            normalizedPage,
            normalizedSize,
            cancellationToken);

        var dtos = items.Select(c =>
        {
            var latestSms = c.Consents
                .Where(x => x.ConsentType == ConsentType.MarketingSms)
                .OrderByDescending(x => x.ConsentedAtUtc)
                .FirstOrDefault()?.Granted ?? false;

            var latestEmail = c.Consents
                .Where(x => x.ConsentType == ConsentType.MarketingEmail)
                .OrderByDescending(x => x.ConsentedAtUtc)
                .FirstOrDefault()?.Granted ?? false;

            return new CustomerListItemDto(
                c.Id,
                c.Name,
                c.Phone,
                c.Email,
                c.Birthday,
                c.Source,
                c.FirstSeenAtUtc,
                c.LastSeenAtUtc,
                c.Visits.Count,
                latestSms,
                latestEmail);
        }).ToList();

        return new PagedResult<CustomerListItemDto>(dtos, totalCount, normalizedPage, normalizedSize);
    }

    public async Task<CustomerDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!_tenantContext.TenantId.HasValue)
            throw new TenantAccessException("Active tenant context is required.");

        var customer = await _customerRepository.GetByIdWithDetailsAsync(id, cancellationToken)
                       ?? throw new NotFoundException("Customer not found.");

        return new CustomerDetailDto(
            customer.Id,
            customer.Name,
            customer.Phone,
            customer.Email,
            customer.Birthday,
            customer.Source,
            customer.FirstSeenAtUtc,
            customer.LastSeenAtUtc,
            customer.Consents
                .OrderByDescending(c => c.ConsentedAtUtc)
                .Select(c => new CustomerConsentDto(
                    c.Id,
                    c.ConsentType,
                    c.Granted,
                    c.ConsentedAtUtc,
                    c.ConsentTextVersion,
                    c.ConsentTextShown,
                    c.Source))
                .ToList(),
            customer.Visits
                .OrderByDescending(v => v.VisitedAtUtc)
                .Select(v => new CustomerVisitDto(
                    v.Id,
                    v.RestaurantBranchId,
                    v.Branch?.Name ?? string.Empty,
                    v.RestaurantTableId,
                    v.Table?.Label,
                    v.VisitedAtUtc))
                .ToList(),
            customer.Rewards
                .OrderByDescending(r => r.IssuedAtUtc)
                .Select(r => new CustomerRewardDto(
                    r.Id,
                    r.RewardType,
                    r.Title,
                    r.Code,
                    r.IssuedAtUtc,
                    r.ExpiresAtUtc,
                    r.Status,
                    r.RedeemedAtUtc))
                .ToList());
    }
}
