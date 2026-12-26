namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// Generates cryptographically secure, human-friendly reward codes without ambiguous characters.
/// </summary>
public interface IRewardCodeGenerator
{
    string GenerateCode(string? restaurantPrefix = null);
}
