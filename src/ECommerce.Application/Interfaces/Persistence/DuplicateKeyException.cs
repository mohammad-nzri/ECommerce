namespace ECommerce.Application.Interfaces.Persistence;

/// <summary>
/// Thrown by the persistence layer when a write violates a unique index.
/// </summary>
public sealed class DuplicateKeyException : Exception
{
    public DuplicateKeyException(string message, Exception? innerException = null, string? indexName = null)
        : base(message, innerException)
    {
        IndexName = indexName;
    }

    /// <summary>
    /// The unique index that was violated, when the database reported it.
    /// </summary>
    public string? IndexName { get; }
}
