using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Orders.Commands;
using ECommerce.Application.Validators;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Events;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Settings;
using ECommerce.SharedKernel.Mediator;
using ECommerce.UnitTests.Fakes;
using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace ECommerce.UnitTests.Application;

public class PlaceOrderCommandHandlerTests
{
    private const string UserId = "user-1";

    private readonly InMemoryRepository<Order> _orders = new();
    private readonly RacingCartRepository _carts = new();
    private readonly InMemoryProductRepository _products = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSettingService _settings = new();
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    private PlaceOrderCommandHandler CreateHandler() => new(
        _orders, _carts, _products, _unitOfWork, _settings, _mediator,
        new PlaceOrderRequestValidator(), new FakeTimeProvider(), NullLogger<PlaceOrderCommandHandler>.Instance);

    private static PlaceOrderCommand Command(string key = "key-1", string? note = null) => new(UserId, "jane@example.com", key, new PlaceOrderRequest
    {
        ShippingAddress = new AddressDto { FullName = "Jane Doe", Line1 = "1 Main St", City = "Berlin", PostalCode = "10115", Country = "DE" },
        Note = note
    });

    private void GivenProduct(string id, decimal price, int stock) =>
        _products.Seed(new Product { Id = id, Name = $"Product {id}", Sku = $"SKU-{id}", Price = price, StockQuantity = stock });

    private void GivenCart(params (string ProductId, int Quantity)[] lines) =>
        _carts.Seed(new Cart { UserId = UserId, Items = lines.Select(l => new CartItem { ProductId = l.ProductId, Quantity = l.Quantity }).ToList() });

    [Fact]
    public async Task Creates_order_with_price_snapshot_and_reserves_stock()
    {
        GivenProduct("p1", 30m, 5);
        GivenProduct("p2", 12.5m, 2);
        GivenCart(("p1", 2), ("p2", 1));

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        result.IsReplay.Should().BeFalse();
        result.Order.Status.Should().Be(OrderStatus.Pending);
        result.Order.Items.Should().HaveCount(2);
        result.Order.Subtotal.Should().Be(72.5m);
        result.Order.ShippingFee.Should().Be(5m);
        result.Order.Total.Should().Be(77.5m);

        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(3);
        (await _products.GetByIdAsync("p2"))!.StockQuantity.Should().Be(1);
        _carts.Documents.Single().Items.Should().BeEmpty();
        await _mediator.Received(1).Publish(Arg.Any<OrderPlacedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Later_price_changes_do_not_affect_the_order()
    {
        GivenProduct("p1", 30m, 5);
        GivenCart(("p1", 1));
        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        var product = (await _products.GetByIdAsync("p1"))!;
        product.Price = 99m;
        await _products.UpdateAsync(product);

        _orders.Documents.Single(o => o.Id == result.Order.Id).Items.Single().UnitPrice.Should().Be(30m);
    }

    [Fact]
    public async Task Same_key_and_body_returns_the_original_order()
    {
        GivenProduct("p1", 30m, 5);
        GivenCart(("p1", 1));
        var handler = CreateHandler();

        var first = await handler.Handle(Command(), CancellationToken.None);
        var second = await handler.Handle(Command(), CancellationToken.None);

        second.IsReplay.Should().BeTrue();
        second.Order.Id.Should().Be(first.Order.Id);
        _orders.Documents.Should().HaveCount(1);
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(4);
    }

    [Fact]
    public async Task Same_key_with_a_different_body_is_rejected()
    {
        GivenProduct("p1", 30m, 5);
        GivenCart(("p1", 1));
        var handler = CreateHandler();
        await handler.Handle(Command(), CancellationToken.None);

        var act = () => handler.Handle(Command(note: "different"), CancellationToken.None);

        (await act.Should().ThrowAsync<ConflictException>()).Which.Code.Should().Be("idempotency_key_reused");
    }

    [Fact]
    public async Task Insufficient_stock_releases_lines_already_reserved()
    {
        _unitOfWork.SupportsTransactions = false;
        GivenProduct("p1", 10m, 5);
        GivenProduct("p2", 10m, 1);
        GivenCart(("p1", 2), ("p2", 3));

        var act = () => CreateHandler().Handle(Command(), CancellationToken.None);

        var error = (await act.Should().ThrowAsync<InsufficientStockException>()).Which;
        error.Code.Should().Be("insufficient_stock");
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(5);
        (await _products.GetByIdAsync("p2"))!.StockQuantity.Should().Be(1);
        _orders.Documents.Should().BeEmpty();
        _carts.Documents.Single().Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Empty_cart_is_rejected()
    {
        var act = () => CreateHandler().Handle(Command(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("cart_empty");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Missing_idempotency_key_is_a_validation_error(string key)
    {
        var act = () => CreateHandler().Handle(Command(key), CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Minimum_order_total_is_enforced()
    {
        _settings.Get<OrderSettings>().MinimumOrderTotal = 50m;
        GivenProduct("p1", 10m, 5);
        GivenCart(("p1", 1));

        var act = () => CreateHandler().Handle(Command(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("minimum_order_total");
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(5);
    }

    [Fact]
    public async Task Unpublished_products_cannot_be_ordered()
    {
        _products.Seed(new Product { Id = "p1", Name = "Hidden", Sku = "H-1", Price = 10m, StockQuantity = 5, Published = false });
        GivenCart(("p1", 1));

        var act = () => CreateHandler().Handle(Command(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("product_unavailable");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(int.MinValue)]
    public async Task Stored_cart_lines_with_invalid_quantities_are_rejected(int quantity)
    {
        GivenProduct("p1", 10m, 10);
        GivenCart(("p1", quantity));

        var act = () => CreateHandler().Handle(Command(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("invalid_quantity");
        (await _products.GetByIdAsync("p1"))!.StockQuantity.Should().Be(10);
        _orders.Documents.Should().BeEmpty();
    }

    [Fact]
    public async Task Orders_with_a_zero_total_are_rejected()
    {
        _settings.Get<OrderSettings>().ShippingFlatRate = 0m;
        _products.Seed(new Product { Id = "free", Name = "Sample", Sku = "FREE", Price = 0m, StockQuantity = 5 });
        GivenCart(("free", 1));

        var act = () => CreateHandler().Handle(Command(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("invalid_order_total");
        (await _products.GetByIdAsync("free"))!.StockQuantity.Should().Be(5);
    }

    [Fact]
    public async Task Items_added_while_the_order_is_placed_stay_in_the_cart()
    {
        GivenProduct("p1", 30m, 5);
        GivenProduct("p2", 10m, 5);
        GivenCart(("p1", 1));
        _carts.AfterNextRead(cart =>
        {
            cart.Items.Single(i => i.ProductId == "p1").Quantity = 3;
            cart.Items.Add(new CartItem { ProductId = "p2", Quantity = 2 });
        });

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        result.Order.Items.Should().ContainSingle().Which.Quantity.Should().Be(1);
        var left = _carts.Documents.Single().Items;
        left.Should().HaveCount(2);
        left.Single(i => i.ProductId == "p1").Quantity.Should().Be(2, "only the ordered unit leaves the cart");
        left.Single(i => i.ProductId == "p2").Quantity.Should().Be(2);
    }
}
