namespace RestaurantAI.Application.Features.Customers;

public interface ICustomerService
{
    Task<PagedResult<CustomerListItemDto>> SearchPagedAsync(
        string? search,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<CustomerDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
