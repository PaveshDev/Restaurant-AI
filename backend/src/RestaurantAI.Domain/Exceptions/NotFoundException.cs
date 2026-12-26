namespace RestaurantAI.Domain.Exceptions;

/// <summary>
/// Thrown when a requested tenant-scoped or public resource does not exist or is inactive.
/// </summary>
public sealed class NotFoundException : DomainException
{
    public NotFoundException(string message) : base(message)
    {
    }
}
