using ECommerce.Domain.Enums;

namespace ECommerce.Domain.Entities;

public class OrderStatusChange
{
    public OrderStatus? From { get; set; }

    public OrderStatus To { get; set; }

    public DateTime ChangedOnUtc { get; set; }

    public string? ChangedBy { get; set; }

    public string? Note { get; set; }
}
