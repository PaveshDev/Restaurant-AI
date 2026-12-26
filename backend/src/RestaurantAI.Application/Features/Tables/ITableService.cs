namespace RestaurantAI.Application.Features.Tables;

public interface ITableService
{
    Task<IReadOnlyList<TableDto>> ListAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<TableDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<TableDto> CreateAsync(CreateTableRequest request, CancellationToken cancellationToken = default);
    Task<TableDto> UpdateAsync(Guid id, UpdateTableRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<TableDto> RotateQrTokenAsync(Guid id, CancellationToken cancellationToken = default);
    Task<QrImageResult> GetQrImageAsync(Guid id, string format, CancellationToken cancellationToken = default);
}
