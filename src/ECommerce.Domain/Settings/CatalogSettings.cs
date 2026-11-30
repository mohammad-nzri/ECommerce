using ECommerce.Domain.Common;

namespace ECommerce.Domain.Settings;

public class CatalogSettings : ISettings
{
    public int DefaultPageSize { get; set; } = 12;

    public int MaxPageSize { get; set; } = 100;

    public bool ShowOutOfStockProducts { get; set; } = true;

    public int ProductCacheMinutes { get; set; } = 60;
}
