using Microsoft.Extensions.Configuration;
using RestaurantAI.Application.Interfaces;

namespace RestaurantAI.Infrastructure.QRCode;

/// <summary>
/// Resolves FRONTEND_URL from configuration to build customer-facing QR scan URLs.
/// </summary>
public sealed class FrontendUrlProvider : IFrontendUrlProvider
{
    private readonly string _baseUrl;

    public FrontendUrlProvider(IConfiguration configuration)
    {
        var raw = configuration["FRONTEND_URL"]
                  ?? configuration["Cors:FrontendUrl"]
                  ?? "http://localhost:5173";
        _baseUrl = raw.Trim().TrimEnd('/');
    }

    public string BuildScanUrl(string qrToken) => $"{_baseUrl}/scan/{Uri.EscapeDataString(qrToken)}";
}
