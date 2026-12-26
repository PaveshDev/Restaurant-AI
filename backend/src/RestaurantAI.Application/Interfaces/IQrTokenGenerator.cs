namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Generates cryptographically random, URL-safe high-entropy QR table tokens.
/// </summary>
public interface IQrTokenGenerator
{
    string GenerateToken();
}
