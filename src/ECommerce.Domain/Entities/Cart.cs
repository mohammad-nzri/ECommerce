using ECommerce.Domain.Common;

namespace ECommerce.Domain.Entities;

/// <summary>
/// A customer's shopping cart. Prices are not stored here; they are read from the catalog
/// every time the cart is viewed so the customer always sees current prices.
/// </summary>
public class Cart : BaseEntity
{
    public string UserId { get; set; } = string.Empty;

    public List<CartItem> Items { get; set; } = [];

    /// <summary>
    /// Incremented on every write; writers only replace the cart when it still has the version they
    /// read. Carts stored before this field existed have none (<c>null</c>).
    /// </summary>
    public int? Version { get; set; }

    public CartItem? FindItem(string productId) => Items.Find(i => i.ProductId == productId);

    public int TotalQuantity => Items.Sum(i => i.Quantity);
}
