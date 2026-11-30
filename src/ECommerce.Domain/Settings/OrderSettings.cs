using ECommerce.Domain.Common;

namespace ECommerce.Domain.Settings;

public class OrderSettings : ISettings
{
    public decimal MinimumOrderTotal { get; set; }

    public int MaxQuantityPerItem { get; set; } = 10;

    public decimal ShippingFlatRate { get; set; } = 5m;

    /// <summary>
    /// Orders with a subtotal at or above this amount ship free. Zero disables free shipping.
    /// </summary>
    public decimal FreeShippingThreshold { get; set; } = 100m;

    public bool AllowCustomerCancelAfterPayment { get; set; } = true;

    /// <summary>
    /// How long after placing an order a customer may still cancel a paid order.
    /// </summary>
    public int CustomerCancellationWindowHours { get; set; } = 24;

    public string OrderNumberPrefix { get; set; } = "ORD";
}
