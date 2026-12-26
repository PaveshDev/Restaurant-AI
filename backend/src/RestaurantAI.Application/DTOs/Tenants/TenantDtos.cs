using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Application.DTOs.Tenants;

public sealed record TenantSummaryDto(
    Guid Id,
    string Name,
    string Slug,
    string ContactEmail,
    string? ContactPhone,
    TenantStatus Status,
    DateTime CreatedAtUtc);

public sealed record UpdateTenantStatusRequest(TenantStatus Status);
