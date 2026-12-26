using System.Net.Mail;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Customers;

public static class PublicSignupValidator
{
    public static (string NormalizedName, string NormalizedPhone, string NormalizedEmail, DateOnly Birthday) ValidateAndNormalize(
        PublicSignupRequest request,
        IPhoneNumberNormalizer phoneNormalizer,
        DateOnly utcToday,
        string? defaultCountryCode = null)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new DomainException("Name is required.");

        var name = request.Name.Trim();
        if (name.Length < 2 || name.Length > 120)
            throw new DomainException("Name must be between 2 and 120 characters.");

        var normalizedPhone = phoneNormalizer.NormalizeToE164(request.Phone, defaultCountryCode);

        if (string.IsNullOrWhiteSpace(request.Email))
            throw new DomainException("Email address is required.");

        var email = request.Email.Trim().ToLowerInvariant();
        if (email.Length > 254 || !IsValidEmail(email))
            throw new DomainException("Please enter a valid email address.");

        if (request.Birthday >= utcToday)
            throw new DomainException("Birthday must be a past date.");

        var minBirthday = utcToday.AddYears(-120);
        var maxBirthday = utcToday.AddYears(-13);
        if (request.Birthday < minBirthday || request.Birthday > maxBirthday)
            throw new DomainException("Please enter a valid birthday (age must be between 13 and 120).");

        return (name, normalizedPhone, email, request.Birthday);
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            var addr = new MailAddress(email);
            return string.Equals(addr.Address, email, StringComparison.OrdinalIgnoreCase) && email.Contains('.');
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
