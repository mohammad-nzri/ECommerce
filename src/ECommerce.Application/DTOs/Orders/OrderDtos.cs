using ECommerce.Domain.Enums;

namespace ECommerce.Application.DTOs.Orders;

public sealed record AddressDto
{
    /// <example>Jane Doe</example>
    public string FullName { get; init; } = string.Empty;

    /// <example>221B Baker Street</example>
    public string Line1 { get; init; } = string.Empty;

    public string? Line2 { get; init; }

    /// <example>London</example>
    public string City { get; init; } = string.Empty;

    /// <example>NW1 6XE</example>
    public string PostalCode { get; init; } = string.Empty;

    /// <example>GB</example>
    public string Country { get; init; } = string.Empty;

    /// <example>+44 20 7224 3688</example>
    public string? Phone { get; init; }
}

public sealed record PlaceOrderRequest
{
    public AddressDto ShippingAddress { get; init; } = new();

    /// <example>Please leave the parcel with the concierge.</example>
    public string? Note { get; init; }
}

public sealed record ChangeOrderStatusRequest
{
    /// <example>Paid</example>
    public OrderStatus Status { get; init; }

    /// <example>Payment captured by the provider.</example>
    public string? Note { get; init; }
}

public sealed record CancelOrderRequest
{
    /// <example>Ordered the wrong size.</example>
    public string? Reason { get; init; }
}

public sealed record OrderListQuery
{
    public OrderStatus? Status { get; init; }

    /// <summary>
    /// Filter by customer. Only honoured for callers allowed to manage orders.
    /// </summary>
    public string? UserId { get; init; }

    /// <example>1</example>
    public int Page { get; init; } = 1;

    /// <example>20</example>
    public int PageSize { get; init; } = 20;
}

public sealed record OrderItemDto
{
    public required string ProductId { get; init; }

    public required string ProductName { get; init; }

    public required string Sku { get; init; }

    public decimal UnitPrice { get; init; }

    public int Quantity { get; init; }

    public decimal LineTotal { get; init; }
}

public sealed record OrderStatusChangeDto
{
    public OrderStatus? From { get; init; }

    public OrderStatus To { get; init; }

    public DateTime ChangedOnUtc { get; init; }

    public string? ChangedBy { get; init; }

    public string? Note { get; init; }
}

public sealed record OrderDto
{
    public required string Id { get; init; }

    /// <example>ORD-20261130-7F3K2Q</example>
    public required string OrderNumber { get; init; }

    public required string UserId { get; init; }

    public required string CustomerEmail { get; init; }

    /// <example>Pending</example>
    public OrderStatus Status { get; init; }

    public IReadOnlyList<OrderItemDto> Items { get; init; } = [];

    public decimal Subtotal { get; init; }

    public decimal ShippingFee { get; init; }

    public decimal Total { get; init; }

    public required string Currency { get; init; }

    public required AddressDto ShippingAddress { get; init; }

    public string? CustomerNote { get; init; }

    public DateTime CreatedOnUtc { get; init; }

    public DateTime? PaidOnUtc { get; init; }

    public DateTime? ShippedOnUtc { get; init; }

    public DateTime? DeliveredOnUtc { get; init; }

    public DateTime? CancelledOnUtc { get; init; }

    public IReadOnlyList<OrderStatusChangeDto> StatusHistory { get; init; } = [];

    /// <summary>
    /// Statuses the order can move to next.
    /// </summary>
    public IReadOnlyList<OrderStatus> AllowedNextStatuses { get; init; } = [];
}

public sealed record OrderSummaryDto
{
    public required string Id { get; init; }

    public required string OrderNumber { get; init; }

    public required string CustomerEmail { get; init; }

    public OrderStatus Status { get; init; }

    public int ItemCount { get; init; }

    public decimal Total { get; init; }

    public required string Currency { get; init; }

    public DateTime CreatedOnUtc { get; init; }
}

public sealed record PlaceOrderResult(OrderDto Order, bool IsReplay);
