using ECommerce.Domain.Settings;

namespace ECommerce.Application.Services;

public static class ShippingCalculator
{
    public static decimal Calculate(decimal subtotal, OrderSettings settings)
    {
        if (subtotal <= 0)
            return 0;

        if (settings.FreeShippingThreshold > 0 && subtotal >= settings.FreeShippingThreshold)
            return 0;

        return settings.ShippingFlatRate;
    }
}
