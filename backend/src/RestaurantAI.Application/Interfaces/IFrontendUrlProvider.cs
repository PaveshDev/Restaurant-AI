namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Builds customer-facing URLs rooted at the configured FRONTEND_URL.
/// </summary>
public interface IFrontendUrlProvider
{
    string BuildScanUrl(string qrToken);
}
