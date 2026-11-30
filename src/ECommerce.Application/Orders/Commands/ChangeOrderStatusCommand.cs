using ECommerce.Application.DTOs.Orders;
using ECommerce.Domain.Enums;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Application.Orders.Commands;

public sealed record ChangeOrderStatusCommand(string OrderId, OrderStatus Status, string? Note, string ChangedBy)
    : IRequest<OrderDto>;
