namespace RestaurantAI.Application.Features.Tables;

public sealed record TableDto(
    Guid Id,
    Guid RestaurantId,
    Guid RestaurantBranchId,
    string BranchName,
    string Label,
    string QrToken,
    string ScanUrl,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record CreateTableRequest(
    Guid RestaurantBranchId,
    string Label,
    bool IsActive = true);

public sealed record UpdateTableRequest(
    string Label,
    bool IsActive);

public sealed record QrImageResult(
    byte[] Content,
    string ContentType,
    string FileName);
