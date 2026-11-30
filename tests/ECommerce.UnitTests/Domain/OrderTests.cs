using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Exceptions;

namespace ECommerce.UnitTests.Domain;

public class OrderTests
{
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ChangeStatus_records_history_and_timestamp()
    {
        var order = new Order { Status = OrderStatus.Pending };

        order.ChangeStatus(OrderStatus.Paid, Now, "admin@example.com", "captured");

        order.Status.Should().Be(OrderStatus.Paid);
        order.PaidOnUtc.Should().Be(Now);
        order.StatusHistory.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { From = OrderStatus.Pending, To = OrderStatus.Paid, ChangedBy = "admin@example.com", Note = "captured" });
    }

    [Fact]
    public void ChangeStatus_rejects_skipping_steps()
    {
        var order = new Order { Status = OrderStatus.Pending };

        var act = () => order.ChangeStatus(OrderStatus.Shipped, Now, "admin");

        act.Should().Throw<InvalidOrderStatusTransitionException>()
            .Which.Should().BeEquivalentTo(new { From = OrderStatus.Pending, To = OrderStatus.Shipped });
        order.Status.Should().Be(OrderStatus.Pending);
        order.StatusHistory.Should().BeEmpty();
    }

    [Fact]
    public void RecalculateTotals_sums_lines_and_shipping()
    {
        var order = new Order
        {
            Items =
            [
                new OrderItem { UnitPrice = 19.99m, Quantity = 2 },
                new OrderItem { UnitPrice = 5.01m, Quantity = 1 }
            ],
            ShippingFee = 4.50m
        };

        order.RecalculateTotals();

        order.Subtotal.Should().Be(44.99m);
        order.Total.Should().Be(49.49m);
    }
}
