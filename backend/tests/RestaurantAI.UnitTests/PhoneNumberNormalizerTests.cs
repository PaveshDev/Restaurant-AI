using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Services;

namespace RestaurantAI.UnitTests;

public sealed class PhoneNumberNormalizerTests
{
    private readonly LibPhoneNumberNormalizer _normalizer = new();

    [Theory]
    [InlineData("+1 (202) 456-1111", null, "+12024561111")]
    [InlineData("077 123 4567", null, "+94771234567")]
    [InlineData("0094 77 123 4567", null, "+94771234567")]
    [InlineData("077 123 4567", "+94", "+94771234567")]
    [InlineData("(202) 456-1111", "US", "+12024561111")]
    [InlineData("020 7946 0958", "GB", "+442079460958")]
    [InlineData("07911 123456", "+44", "+447911123456")]
    [InlineData("9876543210", "IN", "+919876543210")]
    [InlineData("0044 20 7946 0958", "US", "+442079460958")]
    [InlineData("+33 1 42 68 55 00", "US", "+33142685500")]
    public void NormalizeToE164_ValidInputs_ReturnsNormalizedE164(string input, string? defaultCountry, string expected)
    {
        var normalized = _normalizer.NormalizeToE164(input, defaultCountry);
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("", "US")]
    [InlineData("   ", "US")]
    [InlineData("12345", "US")]
    [InlineData("abc-def-ghij", "US")]
    [InlineData("020 7946 0958", "US")] // UK local number is invalid under US default without +44
    [InlineData("+1234567890123456", "US")]
    public void NormalizeToE164_InvalidInputs_ThrowsDomainException(string input, string defaultCountry)
    {
        Assert.Throws<DomainException>(() => _normalizer.NormalizeToE164(input, defaultCountry));
    }

    [Fact]
    public void NormalizeToE164_UnsupportedDefaultCountry_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => _normalizer.NormalizeToE164("2024561111", "XX"));
    }
}
