using ECommerce.Domain.Enums;

namespace ECommerce.Domain.Exceptions;

public class InvalidOrderStatusTransitionException : DomainException
{
    public InvalidOrderStatusTransitionException(OrderStatus from, OrderStatus to)
        : base("invalid_status_transition", $"An order cannot move from {from} to {to}.")
    {
        From = from;
        To = to;
    }

    public OrderStatus From { get; }

    public OrderStatus To { get; }
}
