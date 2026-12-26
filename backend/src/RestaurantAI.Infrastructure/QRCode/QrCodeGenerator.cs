using QRCoder;
using RestaurantAI.Application.Interfaces;

namespace RestaurantAI.Infrastructure.QRCode;

/// <summary>
/// Renders PNG and SVG QR codes using QRCoder without platform-specific drawing dependencies.
/// </summary>
public sealed class QrCodeGenerator : IQrCodeGenerator
{
    public byte[] GeneratePng(string url, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        var qrCode = new PngByteQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule);
    }

    public string GenerateSvg(string url, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        var qrCode = new SvgQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule);
    }
}
