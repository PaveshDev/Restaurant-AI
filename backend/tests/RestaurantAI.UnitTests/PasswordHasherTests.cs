using RestaurantAI.Infrastructure.Identity;

namespace RestaurantAI.UnitTests;

public sealed class PasswordHasherTests
{
    [Fact]
    public void HashAndVerify_ValidPassword_ReturnsTrue()
    {
        var hasher = new PasswordHasher();
        var hash = hasher.Hash("StrongPass#2026");

        Assert.True(hasher.Verify("StrongPass#2026", hash));
        Assert.False(hasher.Verify("WrongPassword", hash));
    }
}
