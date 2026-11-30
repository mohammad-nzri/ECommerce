namespace ECommerce.Application.DTOs.Cart;

public sealed record AddCartItemRequest
{
    /// <example>66f1c2a9e4b0a1b2c3d4e5f6</example>
    public string ProductId { get; init; } = string.Empty;

    /// <example>2</example>
    public int Quantity { get; init; } = 1;
}

public sealed record UpdateCartItemRequest
{
    /// <example>3</example>
    public int Quantity { get; init; }
}

public sealed record CartLineDto
{
    public required string ProductId { get; init; }

    public required string ProductName { get; init; }

    public required string Sku { get; init; }

    public string? PictureUrl { get; init; }

    public decimal UnitPrice { get; init; }

    public int Quantity { get; init; }

    public decimal LineTotal { get; init; }

    public int AvailableQuantity { get; init; }

    /// <summary>
    /// False when the product was unpublished, removed or no longer has enough stock.
    /// </summary>
    public bool IsAvailable { get; init; }
}

public sealed record CartDto
{
    public IReadOnlyList<CartLineDto> Items { get; init; } = [];

    public int TotalQuantity { get; init; }

    /// <example>179.80</example>
    public decimal Subtotal { get; init; }

    /// <example>0</example>
    public decimal ShippingFee { get; init; }

    /// <example>179.80</example>
    public decimal Total { get; init; }

    /// <example>USD</example>
    public string Currency { get; init; } = "USD";

    public IReadOnlyList<string> Warnings { get; init; } = [];
}
