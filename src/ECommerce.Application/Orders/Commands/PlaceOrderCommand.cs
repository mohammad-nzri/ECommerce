using ECommerce.Application.DTOs.Orders;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Application.Orders.Commands;

public sealed record PlaceOrderCommand(string UserId, string CustomerEmail, string IdempotencyKey, PlaceOrderRequest Request)
    : IRequest<PlaceOrderResult>;
