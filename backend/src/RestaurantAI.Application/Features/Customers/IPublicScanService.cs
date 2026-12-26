using RestaurantAI.Application.Features.Menu;

namespace RestaurantAI.Application.Features.Customers;

public interface IPublicScanService
{
    Task<PublicScanInfoDto> GetScanInfoAsync(string qrToken, CancellationToken cancellationToken = default);
    Task<PublicSignupResponse> SignupAsync(string qrToken, PublicSignupRequest request, string? clientIp, CancellationToken cancellationToken = default);
    Task<PublicSignupResponse> SignupAtCounterAsync(string qrToken, PublicSignupRequest request, string? clientIp, CancellationToken cancellationToken);
    Task<PublicMenuDto> GetPublicMenuAsync(string qrToken, CancellationToken cancellationToken = default);
}
