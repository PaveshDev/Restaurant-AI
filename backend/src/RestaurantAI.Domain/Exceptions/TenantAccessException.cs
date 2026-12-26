namespace RestaurantAI.Domain.Exceptions;

/// <summary>
/// Thrown when an operation attempts to access or mutate data outside the active tenant boundary.
/// </summary>
public sealed class TenantAccessException : DomainException
{
    public TenantAccessException(string message) : base(message)
    {
    }
}
