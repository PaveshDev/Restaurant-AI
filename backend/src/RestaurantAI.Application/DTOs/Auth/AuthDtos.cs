using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Application.DTOs.Auth;

public sealed record RegisterRestaurantRequest(
    string RestaurantName,
    string OwnerFirstName,
    string OwnerLastName,
    string Email,
    string Password,
    string? PhoneNumber,
    string? CuisineType,
    string BranchName,
    string BranchAddress,
    string BranchCity);

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record UserSummaryDto(
    Guid Id,
    Guid? TenantId,
    string Email,
    string FirstName,
    string LastName,
    UserRole Role);

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    UserSummaryDto User);
