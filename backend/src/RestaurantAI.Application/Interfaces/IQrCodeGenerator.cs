namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Renders QR code images for table entry URLs.
/// </summary>
public interface IQrCodeGenerator
{
    byte[] GeneratePng(string url, int pixelsPerModule = 10);
    string GenerateSvg(string url, int pixelsPerModule = 10);
}
