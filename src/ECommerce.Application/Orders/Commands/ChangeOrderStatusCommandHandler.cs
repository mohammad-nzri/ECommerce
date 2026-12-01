using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Mappings;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Events;
using ECommerce.Domain.Exceptions;
using ECommerce.SharedKernel.Mediator;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Orders.Commands;

public sealed class ChangeOrderStatusCommandHandler : IRequestHandler<ChangeOrderStatusCommand, OrderDto>
{
    private readonly IRepository<Order> _orders;
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMediator _mediator;
    private readonly TimeProvider _clock;
    private readonly ILogger<ChangeOrderStatusCommandHandler> _logger;

    public ChangeOrderStatusCommandHandler(
        IRepository<Order> orders,
        IProductRepository products,
        IUnitOfWork unitOfWork,
        IMediator mediator,
        TimeProvider clock,
        ILogger<ChangeOrderStatusCommandHandler> logger)
    {
        _orders = orders;
        _products = products;
        _unitOfWork = unitOfWork;
        _mediator = mediator;
        _clock = clock;
        _logger = logger;
    }

    public async Task<OrderDto> Handle(ChangeOrderStatusCommand command, CancellationToken cancellationToken)
    {
        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), command.OrderId);

        if (command.ExpectedStatus is { } expected && order.Status != expected)
            throw new ConflictException("concurrent_update", "The order was changed by someone else. Reload and try again.");

        var previous = order.Status;
        order.ChangeStatus(command.Status, _clock.GetUtcNow().UtcDateTime, command.ChangedBy, command.Note?.Trim());

        await _unitOfWork.ExecuteAsync(async ct =>
        {
            // Only write if nobody changed the status in the meantime; this is what stops a double restock.
            var saved = await _orders.UpdateAsync(order, o => o.Status == previous, ct);
            if (!saved)
                throw new ConflictException("concurrent_update", "The order was changed by someone else. Reload and try again.");

            if (command.Status == OrderStatus.Cancelled)
            {
                foreach (var item in order.Items)
                {
                    var productId = item.ProductId;
                    await _products.IncrementAsync(p => p.Id == productId, p => p.StockQuantity, item.Quantity, ct);
                }
            }

            return order;
        }, cancellationToken);

        _logger.LogInformation("Order {OrderNumber} moved from {From} to {To} by {ChangedBy}",
            order.OrderNumber, previous, order.Status, command.ChangedBy);

        await _mediator.Publish(new OrderStatusChangedEvent(order, previous), cancellationToken);

        return order.ToDto();
    }
}
