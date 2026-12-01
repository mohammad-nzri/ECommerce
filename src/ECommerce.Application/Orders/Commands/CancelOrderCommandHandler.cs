using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Settings;
using ECommerce.SharedKernel.Mediator;

namespace ECommerce.Application.Orders.Commands;

public sealed class CancelOrderCommandHandler : IRequestHandler<CancelOrderCommand, OrderDto>
{
    private readonly IRepository<Order> _orders;
    private readonly ISettingService _settingService;
    private readonly IMediator _mediator;
    private readonly TimeProvider _clock;

    public CancelOrderCommandHandler(IRepository<Order> orders, ISettingService settingService, IMediator mediator, TimeProvider clock)
    {
        _orders = orders;
        _settingService = settingService;
        _mediator = mediator;
        _clock = clock;
    }

    public async Task<OrderDto> Handle(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken);
        if (order is null || order.UserId != command.UserId)
            throw new NotFoundException(nameof(Order), command.OrderId);

        var settings = await _settingService.LoadAsync<OrderSettings>(cancellationToken);
        var (allowed, reason) = OrderCancellationPolicy.CanCustomerCancel(order, settings, _clock.GetUtcNow().UtcDateTime);
        if (!allowed)
            throw new DomainException("cancellation_not_allowed", reason!);

        // The policy was checked against this status; the change only applies if it is still the same.
        var note = string.IsNullOrWhiteSpace(command.Reason) ? "Cancelled by customer" : $"Cancelled by customer: {command.Reason.Trim()}";
        return await _mediator.Send(new ChangeOrderStatusCommand(order.Id, OrderStatus.Cancelled, note, command.CustomerEmail, ExpectedStatus: order.Status), cancellationToken);
    }
}
