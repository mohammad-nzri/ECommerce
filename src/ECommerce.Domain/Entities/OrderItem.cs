namespace ECommerce.Domain.Entities;

/// <summary>
/// A line of an order. Name, SKU and price are copied from the product when the order is placed,
/// so later catalog changes do not rewrite order history.
/// </summary>
public class OrderItem
{
    public string ProductId { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public string Sku { get; set; } = string.Empty;

    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; }

    public decimal LineTotal => UnitPrice * Quantity;
}
