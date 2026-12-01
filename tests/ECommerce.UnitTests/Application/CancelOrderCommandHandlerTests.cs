using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Orders.Commands;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Settings;
using ECommerce.SharedKernel.Mediator;
using ECommerce.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace ECommerce.UnitTests.Application;

public class CancelOrderCommandHandlerTests
{
    private readonly PaidRightAfterReadOrders _orders = new();
    private readonly InMemoryProductRepository _products = new();
    private readonly FakeSettingService _settings = new();
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    public CancelOrderCommandHandlerTests()
    {
        _products.Seed(new Product { Id = "p1", Name = "Mug", Sku = "MUG", Price = 8m, StockQuantity = 3 });
        _orders.Seed(new Order
        {
            Id = "o1",
            UserId = "user-1",
            OrderNumber = "ORD-1",
            Status = OrderStatus.Pending,
            Items = [new OrderItem { ProductId = "p1", ProductName = "Mug", Sku = "MUG", UnitPrice = 8m, Quantity = 2 }]
        });

        var changeStatus = new ChangeOrderStatusCommandHandler(_orders, _products, new FakeUnitOfWork(), _mediator,
            new FakeTimeProvider(), NullLogger<ChangeOrderStatusCommandHandler>.Instance);
        _mediator.Send(Arg.Any<ChangeOrderStatusCommand>(), Arg.Any<CancellationToken>())
            .Returns(call => changeStatus.Handle(call.Arg<ChangeOrderStatusCommand>(), call.Arg<CancellationToken>()));
    }

    [Fact]
    public async Task An_order_paid_after_the_policy_check_is_not_cancelled_by_the_customer()
    {
        _settings.Get<OrderSettings>().AllowCustomerCancelAfterPayment = false;
        _orders.MarkPaidAfterNextRead = true;
        var handler = new CancelOrderCommandHandler(_orders, _settings, _mediator, new FakeTimeProvider());

        var act = () => handler.Handle(new CancelOrderCommand("o1", "user-1", "jane@example.com", null), CancellationToken.None);

        await act.Should().ThrowAsync<DomainException>();
        (await _orders.GetByIdAsync("o1"))!.Status.Should().Be(OrderStatus.Paid);
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(3, "a refused cancellation must not restock");
    }

    [Fact]
    public async Task A_pending_order_is_cancelled_and_restocked()
    {
        var handler = new CancelOrderCommandHandler(_orders, _settings, _mediator, new FakeTimeProvider());

        OrderDto result = await handler.Handle(new CancelOrderCommand("o1", "user-1", "jane@example.com", null), CancellationToken.None);

        result.Status.Should().Be(OrderStatus.Cancelled);
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(5);
    }

    /// <summary>
    /// Simulates support marking the order as paid right after the customer's request read it.
    /// </summary>
    private sealed class PaidRightAfterReadOrders : InMemoryRepository<Order>
    {
        public bool MarkPaidAfterNextRead { get; set; }

        public override async Task<Order?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
        {
            var order = await base.GetByIdAsync(id, cancellationToken);
            if (order is not null && MarkPaidAfterNextRead)
            {
                MarkPaidAfterNextRead = false;
                Mutate(id, stored =>
                {
                    stored.Status = OrderStatus.Paid;
                    return true;
                });
            }

            return order;
        }
    }
}
