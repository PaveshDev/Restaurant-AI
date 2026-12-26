using RestaurantAI.Application.DTOs.Auth;

namespace RestaurantAI.Application.Features.Authentication;

public interface IAuthService
{
    Task<AuthResponse> RegisterRestaurantOwnerAsync(
        RegisterRestaurantRequest request,
        CancellationToken cancellationToken = default);

    Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);

    Task<AuthResponse> RefreshAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default);
}
