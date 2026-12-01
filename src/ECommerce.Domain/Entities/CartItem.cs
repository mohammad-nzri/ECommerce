namespace ECommerce.Domain.Entities;

public class CartItem
{
    /// <summary>
    /// Hard upper bound for a single cart line, independent of store settings. Keeps every
    /// quantity and line total far away from integer and decimal limits.
    /// </summary>
    public const int MaxQuantity = 1000;

    public string ProductId { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public DateTime AddedOnUtc { get; set; }
}
