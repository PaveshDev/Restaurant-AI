namespace RestaurantAI.Domain.Exceptions;

/// <summary>
/// Thrown when an operation violates a uniqueness or state conflict constraint.
/// </summary>
public sealed class ConflictException : DomainException
{
    public ConflictException(string message) : base(message)
    {
    }
}
