using System.Linq.Expressions;
using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Orders.Commands;
using ECommerce.Application.Validators;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Events;
using ECommerce.SharedKernel.Mediator;
using ECommerce.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace ECommerce.UnitTests.Application;

/// <summary>
/// Failures in the middle of placing an order on a server without transactions, where the handler
/// itself has to keep stock and orders consistent.
/// </summary>
public class PlaceOrderFailureTests
{
    private const string UserId = "user-1";

    private sealed class FailingOrders : InMemoryRepository<Order>
    {
        public override Task InsertAsync(Order entity, CancellationToken cancellationToken = default) =>
            throw new TimeoutException("simulated write failure");
    }

    /// <summary>
    /// The first insert collides on the order number index, like a second order that drew the same number.
    /// </summary>
    private sealed class OrderNumberCollisionOnce : InMemoryRepository<Order>
    {
        public List<string> Attempted { get; } = [];

        public override Task InsertAsync(Order entity, CancellationToken cancellationToken = default)
        {
            Attempted.Add(entity.OrderNumber);
            return Attempted.Count == 1
                ? throw new DuplicateKeyException("E11000 duplicate key error collection: shop.orders index: orderNumber_1 dup key", indexName: "orderNumber_1")
                : base.InsertAsync(entity, cancellationToken);
        }
    }

    private sealed class FailingCarts : InMemoryRepository<Cart>
    {
        public bool Fail { get; set; }

        public override Task<bool> UpdateAsync(Cart entity, Expression<Func<Cart, bool>> expectedState, CancellationToken cancellationToken = default) =>
            Fail ? throw new TimeoutException("simulated write failure") : base.UpdateAsync(entity, expectedState, cancellationToken);
    }

    private readonly InMemoryProductRepository _products = new();
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    public PlaceOrderFailureTests()
    {
        _products.Seed(
            new Product { Id = "p1", Name = "Kettle", Sku = "KET", Price = 30m, StockQuantity = 5 },
            new Product { Id = "p2", Name = "Teapot", Sku = "TEA", Price = 20m, StockQuantity = 5 });
    }

    private PlaceOrderCommandHandler Handler(InMemoryRepository<Order> orders, InMemoryRepository<Cart> carts) => new(
        orders, carts, _products, new FakeUnitOfWork { SupportsTransactions = false }, new FakeSettingService(), _mediator,
        new PlaceOrderRequestValidator(), new FakeTimeProvider(), NullLogger<PlaceOrderCommandHandler>.Instance);

    private static PlaceOrderCommand Command() => new(UserId, "jane@example.com", "key-1", new PlaceOrderRequest
    {
        ShippingAddress = new AddressDto { FullName = "Jane Doe", Line1 = "1 Main St", City = "Berlin", PostalCode = "10115", Country = "DE" }
    });

    private static Cart CartWithTwoLines() => new()
    {
        UserId = UserId,
        Items = [new CartItem { ProductId = "p1", Quantity = 2 }, new CartItem { ProductId = "p2", Quantity = 1 }]
    };

    [Fact]
    public async Task Failed_order_insert_puts_reserved_stock_back_and_clears_the_product_cache()
    {
        var carts = new InMemoryRepository<Cart>();
        carts.Seed(CartWithTwoLines());

        var act = () => Handler(new FailingOrders(), carts).Handle(Command(), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(5);
        (await _products.GetByIdAsync("p2"))!.StockQuantity.Should().Be(5);
        carts.Documents.Single().Items.Should().HaveCount(2);
        await _mediator.Received(1).Publish(
            Arg.Is<ProductStockReleasedEvent>(e => e.ProductIds.Count == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Failure_to_empty_the_cart_does_not_undo_a_stored_order()
    {
        var orders = new InMemoryRepository<Order>();
        var carts = new FailingCarts();
        carts.Seed(CartWithTwoLines());
        carts.Fail = true;

        var result = await Handler(orders, carts).Handle(Command(), CancellationToken.None);

        result.IsReplay.Should().BeFalse();
        orders.Documents.Should().ContainSingle();
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(3);
        (await _products.GetByIdAsync("p2"))!.StockQuantity.Should().Be(4);
    }

    /// <summary>
    /// Hides orders from the first lookup, as if a parallel request committed right after it.
    /// </summary>
    private sealed class LateOrders : InMemoryRepository<Order>
    {
        public int HiddenLookups { get; set; }

        public override Task<Order?> FirstOrDefaultAsync(Expression<Func<Order, bool>> filter, CancellationToken cancellationToken = default)
        {
            if (HiddenLookups > 0)
            {
                HiddenLookups--;
                return Task.FromResult<Order?>(null);
            }

            return base.FirstOrDefaultAsync(filter, cancellationToken);
        }
    }

    [Fact]
    public async Task Same_key_request_that_finds_the_cart_already_emptied_gets_the_replay()
    {
        var orders = new LateOrders();
        var carts = new InMemoryRepository<Cart>();
        carts.Seed(CartWithTwoLines());
        var handler = Handler(orders, carts);
        var first = await handler.Handle(Command(), CancellationToken.None);

        orders.HiddenLookups = 1;
        var second = await handler.Handle(Command(), CancellationToken.None);

        second.IsReplay.Should().BeTrue();
        second.Order.Id.Should().Be(first.Order.Id);
        orders.Documents.Should().ContainSingle();
    }

    [Fact]
    public async Task Same_key_request_that_runs_out_of_stock_gets_the_replay()
    {
        var orders = new LateOrders();
        var carts = new InMemoryRepository<Cart>();
        carts.Seed(CartWithTwoLines());
        var handler = Handler(orders, carts);
        var first = await handler.Handle(Command(), CancellationToken.None);

        // The loser still holds the old cart; the winner left too little stock for it.
        var cart = carts.Documents.Single(c => c.UserId == UserId);
        cart.Items = [new CartItem { ProductId = "p1", Quantity = 5 }];
        await carts.UpdateAsync(cart);
        orders.HiddenLookups = 1;

        var second = await handler.Handle(Command(), CancellationToken.None);

        second.IsReplay.Should().BeTrue();
        second.Order.Id.Should().Be(first.Order.Id);
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(3);
    }

    [Fact]
    public async Task An_order_number_collision_is_retried_with_a_new_number()
    {
        var orders = new OrderNumberCollisionOnce();
        var carts = new InMemoryRepository<Cart>();
        carts.Seed(CartWithTwoLines());

        var result = await Handler(orders, carts).Handle(Command(), CancellationToken.None);

        orders.Attempted.Should().HaveCount(2);
        orders.Attempted[1].Should().NotBe(orders.Attempted[0]);
        result.Order.OrderNumber.Should().Be(orders.Attempted[1]);
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(3, "stock is reserved once, for the order that was stored");
        (await _products.GetByIdAsync("p2"))!.StockQuantity.Should().Be(4);
    }
}
