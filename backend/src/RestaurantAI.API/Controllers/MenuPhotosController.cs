using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.API.Controllers;

[ApiController, Route("api/menu/photos"), Authorize(Roles = "RestaurantOwner,RestaurantManager")]
public sealed class MenuPhotosController(IConfiguration config, ITenantContext scope, IHttpClientFactory clients) : ControllerBase
{
    [HttpPost, RequestSizeLimit(9 * 1024 * 1024), EnableRateLimiting("loyalty")]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        if (scope.TenantId is not Guid tenant) throw new TenantAccessException("Restaurant required.");
        if (file.Length is < 12 or > 8 * 1024 * 1024) throw new DomainException("Choose an image up to 8 MB.");
        var cloud = config["CLOUDINARY_CLOUD_NAME"];
        var key = config["CLOUDINARY_API_KEY"];
        var secret = config["CLOUDINARY_API_SECRET"];
        if (string.IsNullOrWhiteSpace(cloud) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(secret))
            return Problem(statusCode: 503, detail: "Photo storage is not configured.");
        await using var stream = file.OpenReadStream();
        var header = new byte[12];
        await stream.ReadExactlyAsync(header, ct);
        stream.Position = 0;
        var extension = ImageExtension(header);
        var id = $"restaurantai/restaurants/{tenant:N}/{Guid.NewGuid():N}";
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var signed = $"overwrite=false&public_id={id}&timestamp={timestamp}";
        var signature = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(signed + secret))).ToLowerInvariant();
        using var body = new MultipartFormDataContent
        {
            { new StringContent("false"), "overwrite" },
            { new StringContent(id), "public_id" },
            { new StringContent(timestamp), "timestamp" },
            { new StringContent(key), "api_key" },
            { new StringContent(signature), "signature" },
            { new StreamContent(stream), "file", "dish." + extension }
        };
        try
        {
            using var client = clients.CreateClient("menu-photos");
            using var response = await client.PostAsync($"https://api.cloudinary.com/v1_1/{cloud}/image/upload", body, ct);
            if (response.IsSuccessStatusCode)
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(ct));
                var url = json.RootElement.GetProperty("secure_url").GetString();
                if (url != null && url.StartsWith($"https://res.cloudinary.com/{cloud}/image/upload/", StringComparison.Ordinal)
                    && json.RootElement.GetProperty("public_id").GetString() == id)
                    return Ok(new { imageUrl = url });
            }
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException ||
                                  e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return Problem(statusCode: 503, detail: "Photo storage unavailable. Try again shortly.");
        }
        return Problem(statusCode: 502, detail: "The image could not be stored. Check the file and try again.");
    }

    private static string ImageExtension(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(new byte[] { 255, 216, 255 })) return "jpg";
        if (header.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return "png";
        if (header.StartsWith("RIFF"u8) && header[8..].SequenceEqual("WEBP"u8)) return "webp";
        throw new DomainException("Use a JPEG, PNG or WebP photo.");
    }
}
