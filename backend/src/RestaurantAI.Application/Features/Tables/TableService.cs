using System.Text;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Tables;

/// <summary>
/// Manages tenant-scoped dining tables, high-entropy QR token rotation, and QR image generation.
/// </summary>
public sealed class TableService : ITableService
{
    private readonly ITableRepository _tableRepository;
    private readonly IIdentityRepository _identityRepository;
    private readonly ITenantContext _tenantContext;
    private readonly IQrTokenGenerator _qrTokenGenerator;
    private readonly IQrCodeGenerator _qrCodeGenerator;
    private readonly IFrontendUrlProvider _frontendUrlProvider;

    public TableService(
        ITableRepository tableRepository,
        IIdentityRepository identityRepository,
        ITenantContext tenantContext,
        IQrTokenGenerator qrTokenGenerator,
        IQrCodeGenerator qrCodeGenerator,
        IFrontendUrlProvider frontendUrlProvider)
    {
        _tableRepository = tableRepository;
        _identityRepository = identityRepository;
        _tenantContext = tenantContext;
        _qrTokenGenerator = qrTokenGenerator;
        _qrCodeGenerator = qrCodeGenerator;
        _frontendUrlProvider = frontendUrlProvider;
    }

    public async Task<IReadOnlyList<TableDto>> ListAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        RequireTenant();
        var tables = await _tableRepository.ListAsync(branchId, cancellationToken);
        return tables.Select(MapDto).ToList();
    }

    public async Task<TableDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireTenant();
        var table = await _tableRepository.GetByIdAsync(id, cancellationToken)
                    ?? throw new NotFoundException("Table not found.");
        return MapDto(table);
    }

    public async Task<TableDto> CreateAsync(CreateTableRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        TableValidators.ValidateCreate(request);

        var restaurant = await _identityRepository.GetCurrentRestaurantAsync(cancellationToken)
                         ?? throw new NotFoundException("Restaurant profile not found for current tenant.");

        var branch = await _tableRepository.GetBranchByIdAsync(request.RestaurantBranchId, cancellationToken)
                     ?? throw new NotFoundException("Restaurant branch not found.");

        if (branch.RestaurantId != restaurant.Id)
            throw new TenantAccessException("Branch does not belong to the active restaurant.");

        var token = await GenerateUniqueQrTokenAsync(cancellationToken);
        var table = new RestaurantTable(
            tenantId,
            restaurant.Id,
            branch.Id,
            request.Label,
            token,
            request.IsActive);

        await _tableRepository.AddAsync(table, cancellationToken);
        await _tableRepository.SaveChangesAsync(cancellationToken);

        return MapDto(table, branch.Name);
    }

    public async Task<TableDto> UpdateAsync(Guid id, UpdateTableRequest request, CancellationToken cancellationToken = default)
    {
        RequireTenant();
        TableValidators.ValidateUpdate(request);

        var table = await _tableRepository.GetByIdAsync(id, cancellationToken)
                    ?? throw new NotFoundException("Table not found.");

        table.Update(request.Label, request.IsActive);
        await _tableRepository.SaveChangesAsync(cancellationToken);

        return MapDto(table);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireTenant();
        var table = await _tableRepository.GetByIdAsync(id, cancellationToken)
                    ?? throw new NotFoundException("Table not found.");

        _tableRepository.Remove(table);
        await _tableRepository.SaveChangesAsync(cancellationToken);
    }

    public async Task<TableDto> RotateQrTokenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireTenant();
        var table = await _tableRepository.GetByIdAsync(id, cancellationToken)
                    ?? throw new NotFoundException("Table not found.");

        var newToken = await GenerateUniqueQrTokenAsync(cancellationToken);
        table.RotateQrToken(newToken);
        await _tableRepository.SaveChangesAsync(cancellationToken);

        return MapDto(table);
    }

    public async Task<QrImageResult> GetQrImageAsync(Guid id, string format, CancellationToken cancellationToken = default)
    {
        RequireTenant();
        var table = await _tableRepository.GetByIdAsync(id, cancellationToken)
                    ?? throw new NotFoundException("Table not found.");

        var url = _frontendUrlProvider.BuildScanUrl(table.QrToken);
        var normalizedFormat = (format ?? "png").Trim().ToLowerInvariant();

        if (normalizedFormat == "svg")
        {
            var svg = _qrCodeGenerator.GenerateSvg(url);
            return new QrImageResult(
                Encoding.UTF8.GetBytes(svg),
                "image/svg+xml",
                $"table-{SanitizeFileSegment(table.Label)}.svg");
        }

        if (normalizedFormat == "png")
        {
            var png = _qrCodeGenerator.GeneratePng(url);
            return new QrImageResult(
                png,
                "image/png",
                $"table-{SanitizeFileSegment(table.Label)}.png");
        }

        throw new DomainException("Supported QR formats are 'png' and 'svg'.");
    }

    private Guid RequireTenant()
    {
        if (!_tenantContext.TenantId.HasValue)
            throw new TenantAccessException("Active tenant context is required.");
        return _tenantContext.TenantId.Value;
    }

    private async Task<string> GenerateUniqueQrTokenAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var token = _qrTokenGenerator.GenerateToken();
            if (!await _tableRepository.QrTokenExistsAsync(token, cancellationToken))
            {
                return token;
            }
        }

        throw new DomainException("Unable to generate a unique QR token. Please try again.");
    }

    private TableDto MapDto(RestaurantTable table) => MapDto(table, table.Branch?.Name ?? string.Empty);

    private TableDto MapDto(RestaurantTable table, string branchName) =>
        new(
            table.Id,
            table.RestaurantId,
            table.RestaurantBranchId,
            branchName,
            table.Label,
            table.QrToken,
            _frontendUrlProvider.BuildScanUrl(table.QrToken),
            table.IsActive,
            table.CreatedAtUtc);

    private static string SanitizeFileSegment(string value)
    {
        var chars = value.Trim().ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '-')
            .ToArray();
        var cleaned = new string(chars).Trim('-');
        return string.IsNullOrEmpty(cleaned) ? "qr" : cleaned;
    }
}
