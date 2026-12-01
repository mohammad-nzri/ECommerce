using ECommerce.Application.DTOs.Orders;
using ECommerce.Domain.Enums;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Application.Orders.Commands;

/// <summary>
/// Moves an order to <c>Status</c>. When <c>ExpectedStatus</c> is set, the change only happens if the
/// order still has that status; callers that decided on an earlier read (such as the customer
/// cancellation policy) pass the status they checked.
/// </summary>
public sealed record ChangeOrderStatusCommand(string OrderId, OrderStatus Status, string? Note, string ChangedBy, OrderStatus? ExpectedStatus = null)
    : IRequest<OrderDto>;
