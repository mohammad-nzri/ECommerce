using ECommerce.Application.Orders;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Settings;

namespace ECommerce.UnitTests.Application;

public class OrderCancellationPolicyTests
{
    private static readonly DateTime PlacedAt = new(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc);

    private static Order OrderWith(OrderStatus status) => new() { Status = status, CreatedOnUtc = PlacedAt };

    [Fact]
    public void Pending_orders_can_always_be_cancelled()
    {
        var (allowed, _) = OrderCancellationPolicy.CanCustomerCancel(OrderWith(OrderStatus.Pending), new OrderSettings(), PlacedAt.AddDays(10));

        allowed.Should().BeTrue();
    }

    [Fact]
    public void Paid_orders_can_be_cancelled_inside_the_window()
    {
        var settings = new OrderSettings { CustomerCancellationWindowHours = 24 };

        var (allowed, _) = OrderCancellationPolicy.CanCustomerCancel(OrderWith(OrderStatus.Paid), settings, PlacedAt.AddHours(23));

        allowed.Should().BeTrue();
    }

    [Fact]
    public void Paid_orders_cannot_be_cancelled_after_the_window()
    {
        var settings = new OrderSettings { CustomerCancellationWindowHours = 24 };

        var (allowed, reason) = OrderCancellationPolicy.CanCustomerCancel(OrderWith(OrderStatus.Paid), settings, PlacedAt.AddHours(25));

        allowed.Should().BeFalse();
        reason.Should().Contain("24 hours");
    }

    [Fact]
    public void Paid_orders_cannot_be_cancelled_when_disabled()
    {
        var settings = new OrderSettings { AllowCustomerCancelAfterPayment = false };

        var (allowed, _) = OrderCancellationPolicy.CanCustomerCancel(OrderWith(OrderStatus.Paid), settings, PlacedAt);

        allowed.Should().BeFalse();
    }

    [Theory]
    [InlineData(OrderStatus.Shipped)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void Later_statuses_cannot_be_cancelled(OrderStatus status)
    {
        var (allowed, _) = OrderCancellationPolicy.CanCustomerCancel(OrderWith(status), new OrderSettings(), PlacedAt);

        allowed.Should().BeFalse();
    }
}
