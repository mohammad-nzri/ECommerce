using ECommerce.Application.DTOs.Cart;
using ECommerce.Application.Services;
using ECommerce.Application.Validators;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Settings;
using ECommerce.UnitTests.Fakes;

namespace ECommerce.UnitTests.Application;

public class CartServiceTests
{
    private readonly RacingCartRepository _carts = new();
    private readonly InMemoryProductRepository _products = new();
    private readonly FakeSettingService _settings = new();

    public CartServiceTests()
    {
        _products.Seed(
            new Product { Id = "p1", Name = "Desk Lamp", Sku = "LAMP", Price = 40m, StockQuantity = 4 },
            new Product { Id = "p2", Name = "Notebook", Sku = "NOTE", Price = 15m, StockQuantity = 50 });
    }

    private CartService CreateService() => new(
        _carts, _products, _settings, new FakeCurrentUser(),
        new AddCartItemRequestValidator(), new UpdateCartItemRequestValidator(), new FakeTimeProvider());

    [Fact]
    public async Task Adding_the_same_product_merges_quantities()
    {
        var service = CreateService();

        await service.AddItemAsync(new AddCartItemRequest { ProductId = "p1", Quantity = 1 });
        var cart = await service.AddItemAsync(new AddCartItemRequest { ProductId = "p1", Quantity = 2 });

        cart.Items.Should().ContainSingle().Which.Quantity.Should().Be(3);
        cart.Subtotal.Should().Be(120m);
    }

    [Fact]
    public async Task Cannot_add_more_than_available_stock()
    {
        var act = () => CreateService().AddItemAsync(new AddCartItemRequest { ProductId = "p1", Quantity = 5 });

        await act.Should().ThrowAsync<InsufficientStockException>();
    }

    [Fact]
    public async Task Respects_the_per_item_limit()
    {
        _settings.Get<OrderSettings>().MaxQuantityPerItem = 3;

        var act = () => CreateService().AddItemAsync(new AddCartItemRequest { ProductId = "p2", Quantity = 4 });

        await act.Should().ThrowAsync<DomainException>();
    }

    [Fact]
    public async Task Free_shipping_applies_above_threshold()
    {
        var service = CreateService();

        var below = await service.AddItemAsync(new AddCartItemRequest { ProductId = "p2", Quantity = 1 });
        below.ShippingFee.Should().Be(5m);

        var above = await service.AddItemAsync(new AddCartItemRequest { ProductId = "p1", Quantity = 3 });
        above.ShippingFee.Should().Be(0m);
        above.Total.Should().Be(135m);
    }

    [Fact]
    public async Task Unknown_product_is_not_found()
    {
        var act = () => CreateService().AddItemAsync(new AddCartItemRequest { ProductId = "nope", Quantity = 1 });

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1001)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public async Task Rejects_quantities_outside_the_allowed_range(int quantity)
    {
        var act = () => CreateService().AddItemAsync(new AddCartItemRequest { ProductId = "p2", Quantity = quantity });

        await act.Should().ThrowAsync<FluentValidation.ValidationException>();
        _carts.Documents.Should().BeEmpty();
    }

    [Fact]
    public async Task Adding_to_an_existing_line_cannot_overflow()
    {
        var service = CreateService();
        await service.AddItemAsync(new AddCartItemRequest { ProductId = "p2", Quantity = 1 });

        var act = () => service.AddItemAsync(new AddCartItemRequest { ProductId = "p2", Quantity = int.MaxValue });

        await act.Should().ThrowAsync<Exception>();
        _carts.Documents.Single().Items.Single().Quantity.Should().Be(1);
    }

    [Fact]
    public async Task A_line_added_by_a_parallel_request_is_not_lost()
    {
        var service = CreateService();
        await service.AddItemAsync(new AddCartItemRequest { ProductId = "p1", Quantity = 1 });
        _carts.BeforeNextUpdate(cart => cart.Items.Add(new CartItem { ProductId = "p2", Quantity = 2 }));

        var result = await service.AddItemAsync(new AddCartItemRequest { ProductId = "p1", Quantity = 1 });

        result.Items.Should().HaveCount(2);
        var stored = _carts.Documents.Single();
        stored.Items.Single(i => i.ProductId == "p1").Quantity.Should().Be(2);
        stored.Items.Single(i => i.ProductId == "p2").Quantity.Should().Be(2);
    }

    [Fact]
    public async Task A_removal_does_not_undo_a_parallel_change()
    {
        var service = CreateService();
        await service.AddItemAsync(new AddCartItemRequest { ProductId = "p1", Quantity = 1 });
        await service.AddItemAsync(new AddCartItemRequest { ProductId = "p2", Quantity = 1 });
        _carts.BeforeNextUpdate(cart => cart.Items.Single(i => i.ProductId == "p2").Quantity = 5);

        await service.RemoveItemAsync("p1");

        _carts.Documents.Single().Items.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }
}
