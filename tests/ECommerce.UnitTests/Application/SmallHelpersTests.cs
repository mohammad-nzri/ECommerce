using ECommerce.Application.Orders;
using ECommerce.Application.Services;
using ECommerce.Application.Validators;
using ECommerce.Domain.Settings;

namespace ECommerce.UnitTests.Application;

public class ShippingCalculatorTests
{
    private readonly OrderSettings _settings = new() { ShippingFlatRate = 5m, FreeShippingThreshold = 100m };

    [Theory]
    [InlineData(0, 0)]
    [InlineData(20, 5)]
    [InlineData(99.99, 5)]
    [InlineData(100, 0)]
    [InlineData(250, 0)]
    public void Charges_flat_rate_below_threshold(decimal subtotal, decimal expected)
    {
        ShippingCalculator.Calculate(subtotal, _settings).Should().Be(expected);
    }

    [Fact]
    public void Zero_threshold_disables_free_shipping()
    {
        ShippingCalculator.Calculate(1000m, new OrderSettings { ShippingFlatRate = 7m, FreeShippingThreshold = 0 }).Should().Be(7m);
    }
}

public class SlugGeneratorTests
{
    [Theory]
    [InlineData("Mechanical Keyboard K2", "mechanical-keyboard-k2")]
    [InlineData("  Home & Kitchen  ", "home-kitchen")]
    [InlineData("Café Crème", "cafe-creme")]
    [InlineData("C# -- in depth!", "c-in-depth")]
    [InlineData("", "")]
    public void Produces_url_friendly_slugs(string input, string expected)
    {
        SlugGenerator.Generate(input).Should().Be(expected);
    }
}

public class OrderNumberGeneratorTests
{
    [Fact]
    public void Uses_prefix_date_and_unambiguous_suffix()
    {
        var number = OrderNumberGenerator.Create("ORD", new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc));

        number.Should().MatchRegex("^ORD-20261130-[2-9A-HJ-NP-Z]{6}$");
    }
}

public class PasswordPolicyTests
{
    [Fact]
    public void Reports_every_unmet_rule()
    {
        var policy = new SecuritySettings { PasswordMinLength = 8, PasswordRequireDigit = true, PasswordRequireUppercase = true, PasswordRequireNonAlphanumeric = true };

        PasswordPolicy.Check("abc", policy).Should().HaveCount(4);
    }

    [Fact]
    public void Accepts_a_compliant_password()
    {
        PasswordPolicy.Check("Str0ngPassword", new SecuritySettings()).Should().BeEmpty();
    }
}
