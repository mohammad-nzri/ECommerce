using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Settings;

namespace ECommerce.Application.Orders;

/// <summary>
/// Rules for cancellations requested by the customer. Staff use the status endpoint and are only
/// limited by the state machine.
/// </summary>
public static class OrderCancellationPolicy
{
    public static (bool Allowed, string? Reason) CanCustomerCancel(Order order, OrderSettings settings, DateTime utcNow)
    {
        switch (order.Status)
        {
            case OrderStatus.Pending:
                return (true, null);

            case OrderStatus.Paid when !settings.AllowCustomerCancelAfterPayment:
                return (false, "Paid orders can only be cancelled by customer support.");

            case OrderStatus.Paid when utcNow > order.CreatedOnUtc.AddHours(settings.CustomerCancellationWindowHours):
                return (false, $"Paid orders can only be cancelled within {settings.CustomerCancellationWindowHours} hours of purchase.");

            case OrderStatus.Paid:
                return (true, null);

            default:
                return (false, $"An order that is {order.Status} can no longer be cancelled.");
        }
    }
}
