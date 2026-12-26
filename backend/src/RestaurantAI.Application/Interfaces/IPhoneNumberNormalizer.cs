namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Normalizes and validates phone numbers into E.164 format.
/// </summary>
public interface IPhoneNumberNormalizer
{
    string DefaultCountryCode { get; }
    string NormalizeCountryCode(string input);
    string NormalizeToE164(string rawPhone, string? defaultCountryCode = null);
}
