using ECommerce.Application.DTOs.Catalog;
using ECommerce.Application.DTOs.Orders;
using ECommerce.Application.Validators;

namespace ECommerce.UnitTests.Application;

public class ValidatorTests
{
    [Fact]
    public void Place_order_requires_a_complete_address()
    {
        var result = new PlaceOrderRequestValidator().Validate(new PlaceOrderRequest
        {
            ShippingAddress = new AddressDto { FullName = "Jane", Line1 = "", City = "London", PostalCode = "N1", Country = "GBR" }
        });

        result.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo("ShippingAddress.Line1", "ShippingAddress.Country");
    }

    [Fact]
    public void Product_old_price_must_exceed_price()
    {
        var result = new ProductRequestValidator().Validate(new ProductRequest
        {
            Name = "Lamp",
            Sku = "LAMP-1",
            CategoryId = "c1",
            Price = 20m,
            OldPrice = 15m
        });

        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(ProductRequest.OldPrice));
    }

    [Fact]
    public void Product_list_rejects_unknown_sort_field()
    {
        var result = new ProductListQueryValidator().Validate(new ProductListQuery { SortBy = "rating" });

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Product_price_allows_two_decimals_only()
    {
        var result = new ProductRequestValidator().Validate(new ProductRequest { Name = "Lamp", Sku = "L1", CategoryId = "c1", Price = 9.999m });

        result.Errors.Should().Contain(e => e.PropertyName == nameof(ProductRequest.Price));
    }

    [Theory]
    [InlineData("https://cdn.example.com/lamp.jpg", true)]
    [InlineData("http://cdn.example.com/lamp.jpg", true)]
    [InlineData("/images/lamp.jpg", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("JavaScript:alert(1)", false)]
    [InlineData("data:image/svg+xml;base64,PHN2Zz4=", false)]
    [InlineData("//evil.example.com/x.jpg", false)]
    [InlineData("/\\evil.example.com/x.jpg", false)]
    [InlineData("file:///etc/passwd", false)]
    public void Picture_urls_must_be_web_urls_or_site_paths(string url, bool valid)
    {
        var result = new ProductRequestValidator().Validate(new ProductRequest
        {
            Name = "Lamp",
            Sku = "L1",
            CategoryId = "c1",
            Price = 10m,
            Pictures = [new ProductPictureDto { Url = url }]
        });

        result.IsValid.Should().Be(valid, string.Join("; ", result.Errors.Select(e => e.ErrorMessage)));
    }
}
