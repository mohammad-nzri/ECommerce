using ECommerce.Domain.Common;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Exceptions;

namespace ECommerce.Domain.Entities;

public class Order : BaseEntity
{
    public string OrderNumber { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;

    public string CustomerEmail { get; set; } = string.Empty;

    public List<OrderItem> Items { get; set; } = [];

    public decimal Subtotal { get; set; }

    public decimal ShippingFee { get; set; }

    public decimal Total { get; set; }

    public string Currency { get; set; } = "USD";

    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    public Address ShippingAddress { get; set; } = new();

    public string? CustomerNote { get; set; }

    /// <summary>
    /// Client-supplied key that makes order placement safe to retry. Unique per user.
    /// </summary>
    public string IdempotencyKey { get; set; } = string.Empty;

    /// <summary>
    /// Hash of the request body that created the order, used to reject a key reused with a different payload.
    /// </summary>
    public string RequestFingerprint { get; set; } = string.Empty;

    public DateTime? PaidOnUtc { get; set; }

    public DateTime? ShippedOnUtc { get; set; }

    public DateTime? DeliveredOnUtc { get; set; }

    public DateTime? CancelledOnUtc { get; set; }

    public List<OrderStatusChange> StatusHistory { get; set; } = [];

    /// <summary>
    /// Moves the order to <paramref name="next"/> if the transition is allowed and records it in the history.
    /// </summary>
    public void ChangeStatus(OrderStatus next, DateTime utcNow, string? changedBy, string? note = null)
    {
        if (!OrderStatusTransitions.CanTransition(Status, next))
            throw new InvalidOrderStatusTransitionException(Status, next);

        StatusHistory.Add(new OrderStatusChange
        {
            From = Status,
            To = next,
            ChangedOnUtc = utcNow,
            ChangedBy = changedBy,
            Note = note
        });

        Status = next;
        UpdatedOnUtc = utcNow;

        switch (next)
        {
            case OrderStatus.Paid:
                PaidOnUtc = utcNow;
                break;
            case OrderStatus.Shipped:
                ShippedOnUtc = utcNow;
                break;
            case OrderStatus.Delivered:
                DeliveredOnUtc = utcNow;
                break;
            case OrderStatus.Cancelled:
                CancelledOnUtc = utcNow;
                break;
        }
    }

    public void RecalculateTotals()
    {
        Subtotal = Items.Sum(i => i.LineTotal);
        Total = Subtotal + ShippingFee;
    }
}
