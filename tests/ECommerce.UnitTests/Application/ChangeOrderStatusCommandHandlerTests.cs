using ECommerce.Application.Orders.Commands;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Events;
using ECommerce.Domain.Exceptions;
using ECommerce.SharedKernel.Mediator;
using ECommerce.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace ECommerce.UnitTests.Application;

public class ChangeOrderStatusCommandHandlerTests
{
    private readonly InMemoryRepository<Order> _orders = new();
    private readonly InMemoryProductRepository _products = new();
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    public ChangeOrderStatusCommandHandlerTests()
    {
        _products.Seed(new Product { Id = "p1", Name = "Mug", Sku = "MUG", Price = 8m, StockQuantity = 3 });
        _orders.Seed(new Order
        {
            Id = "o1",
            OrderNumber = "ORD-1",
            Status = OrderStatus.Pending,
            Items = [new OrderItem { ProductId = "p1", ProductName = "Mug", Sku = "MUG", UnitPrice = 8m, Quantity = 2 }]
        });
    }

    private ChangeOrderStatusCommandHandler CreateHandler() =>
        new(_orders, _products, new FakeUnitOfWork(), _mediator, new FakeTimeProvider(), NullLogger<ChangeOrderStatusCommandHandler>.Instance);

    [Fact]
    public async Task Moves_order_forward_and_publishes_event()
    {
        var dto = await CreateHandler().Handle(new ChangeOrderStatusCommand("o1", OrderStatus.Paid, "captured", "admin"), CancellationToken.None);

        dto.Status.Should().Be(OrderStatus.Paid);
        dto.AllowedNextStatuses.Should().BeEquivalentTo([OrderStatus.Shipped, OrderStatus.Cancelled]);
        (await _orders.GetByIdAsync("o1"))!.Status.Should().Be(OrderStatus.Paid);
        await _mediator.Received(1).Publish(
            Arg.Is<OrderStatusChangedEvent>(e => e.PreviousStatus == OrderStatus.Pending), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cancelling_returns_items_to_stock()
    {
        await CreateHandler().Handle(new ChangeOrderStatusCommand("o1", OrderStatus.Cancelled, null, "admin"), CancellationToken.None);

        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(5);
    }

    [Fact]
    public async Task Cancelling_twice_does_not_restock_twice()
    {
        var handler = CreateHandler();
        await handler.Handle(new ChangeOrderStatusCommand("o1", OrderStatus.Cancelled, null, "admin"), CancellationToken.None);

        var act = () => handler.Handle(new ChangeOrderStatusCommand("o1", OrderStatus.Cancelled, null, "admin"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOrderStatusTransitionException>();
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(5);
    }

    [Fact]
    public async Task Invalid_transition_leaves_order_unchanged()
    {
        var act = () => CreateHandler().Handle(new ChangeOrderStatusCommand("o1", OrderStatus.Delivered, null, "admin"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOrderStatusTransitionException>();
        (await _orders.GetByIdAsync("o1"))!.Status.Should().Be(OrderStatus.Pending);
    }

    [Fact]
    public async Task Unknown_order_is_not_found()
    {
        var act = () => CreateHandler().Handle(new ChangeOrderStatusCommand("missing", OrderStatus.Paid, null, "admin"), CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>();
    }
}
