using Microsoft.Extensions.Configuration;
using PhoneNumbers;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Infrastructure.Services;

/// <summary>
/// Normalizes and validates phone numbers into E.164 format using libphonenumber-csharp
/// and the restaurant's configured default country code (or system default).
/// </summary>
public sealed class LibPhoneNumberNormalizer : IPhoneNumberNormalizer
{
    private readonly PhoneNumberUtil _phoneUtil = PhoneNumberUtil.GetInstance();
    private readonly string _fallbackRegion;
    public string DefaultCountryCode => _fallbackRegion;
    public string NormalizeCountryCode(string input) =>
        ResolveRegionCode(input) ?? throw new DomainException("Default country code is required.");

    public LibPhoneNumberNormalizer(IConfiguration? configuration = null)
    {
        var configured = configuration?["PhoneSettings:DefaultCountryCode"]
                         ?? configuration?["DEFAULT_COUNTRY_CODE"]
                         ?? "LK";
        _fallbackRegion = ResolveRegionCode(configured) ?? "LK";
    }

    public string NormalizeToE164(string rawPhone, string? defaultCountryCode = null)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
            throw new DomainException("Phone number is required.");

        var trimmed = rawPhone.Trim();
        if (trimmed.StartsWith("00", StringComparison.Ordinal))
        {
            trimmed = "+" + trimmed[2..];
        }
        var region = ResolveRegionCode(defaultCountryCode) ?? _fallbackRegion;

        try
        {
            var parsed = _phoneUtil.Parse(trimmed, region);
            if (!_phoneUtil.IsValidNumber(parsed))
            {
                throw new DomainException("Phone number is not valid for the expected country or international format.");
            }

            return _phoneUtil.Format(parsed, PhoneNumberFormat.E164);
        }
        catch (NumberParseException ex)
        {
            throw new DomainException($"Phone number could not be parsed: {ex.Message}");
        }
    }

    private string? ResolveRegionCode(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        var trimmed = input.Trim().ToUpperInvariant();
        if (trimmed.Length == 2 && _phoneUtil.GetSupportedRegions().Contains(trimmed))
        {
            return trimmed;
        }

        var digits = trimmed.TrimStart('+');
        if (int.TryParse(digits, out var callingCode) && callingCode > 0)
        {
            var region = _phoneUtil.GetRegionCodeForCountryCode(callingCode);
            if (!string.IsNullOrEmpty(region) && region != "ZZ")
            {
                return region;
            }
        }

        throw new DomainException($"Unsupported default country code '{input}'. Use an ISO 3166-1 alpha-2 code (e.g. LK, GB, IN).");
    }
}
