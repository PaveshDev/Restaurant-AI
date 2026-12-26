using System.Security.Cryptography;
using RestaurantAI.Application.Interfaces;

namespace RestaurantAI.Infrastructure.Services;

/// <summary>
/// Generates cryptographically secure, human-friendly reward codes using an unambiguous alphabet
/// (excludes 0, O, 1, I, L) and optional sanitized restaurant prefix.
/// </summary>
public sealed class RewardCodeGenerator : IRewardCodeGenerator
{
    public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    private const int RandomSegmentLength = 8;

    public string GenerateCode(string? restaurantPrefix = null)
    {
        Span<char> randomChars = stackalloc char[RandomSegmentLength];
        for (var i = 0; i < RandomSegmentLength; i++)
        {
            randomChars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        var codeBody = new string(randomChars);
        var sanitizedPrefix = SanitizePrefix(restaurantPrefix);

        return string.IsNullOrEmpty(sanitizedPrefix)
            ? codeBody
            : $"{sanitizedPrefix}-{codeBody}";
    }

    private static string SanitizePrefix(string? rawPrefix)
    {
        if (string.IsNullOrWhiteSpace(rawPrefix))
            return string.Empty;

        Span<char> buffer = stackalloc char[4];
        var count = 0;
        foreach (var ch in rawPrefix.Trim().ToUpperInvariant())
        {
            var mapped = ch switch
            {
                '0' or 'O' => '\0',
                '1' or 'I' or 'L' => '\0',
                _ when Alphabet.Contains(ch) => ch,
                _ => '\0'
            };

            if (mapped != '\0')
            {
                buffer[count++] = mapped;
                if (count == 3)
                    break;
            }
        }

        return count == 0 ? string.Empty : new string(buffer[..count]);
    }
}
