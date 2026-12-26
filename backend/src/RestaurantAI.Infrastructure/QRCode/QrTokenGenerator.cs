using System.Security.Cryptography;
using RestaurantAI.Application.Interfaces;

namespace RestaurantAI.Infrastructure.QRCode;

/// <summary>
/// Generates 192-bit URL-safe high-entropy tokens for QR table entry links.
/// </summary>
public sealed class QrTokenGenerator : IQrTokenGenerator
{
    public string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(24);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }
}
