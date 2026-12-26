using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Application.Interfaces;

public interface IJwtTokenGenerator
{
    (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(User user);
    string GenerateRefreshToken();
    string HashToken(string rawToken);
}
