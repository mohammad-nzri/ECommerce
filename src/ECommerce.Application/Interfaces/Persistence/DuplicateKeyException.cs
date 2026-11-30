namespace ECommerce.Application.Interfaces.Persistence;

/// <summary>
/// Thrown by the persistence layer when a write violates a unique index.
/// </summary>
public sealed class DuplicateKeyException : Exception
{
    public DuplicateKeyException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
