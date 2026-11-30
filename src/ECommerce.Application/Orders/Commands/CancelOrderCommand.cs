using ECommerce.Application.DTOs.Orders;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Application.Orders.Commands;

/// <summary>
/// A customer cancelling one of their own orders.
/// </summary>
public sealed record CancelOrderCommand(string OrderId, string UserId, string CustomerEmail, string? Reason)
    : IRequest<OrderDto>;
