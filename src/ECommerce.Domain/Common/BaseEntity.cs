namespace ECommerce.Domain.Common;

/// <summary>
/// Base type for every document stored in its own collection.
/// </summary>
public abstract class BaseEntity
{
    /// <summary>
    /// Document identifier. Assigned by the persistence layer on insert when empty.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    public DateTime CreatedOnUtc { get; set; }

    public DateTime? UpdatedOnUtc { get; set; }
}
