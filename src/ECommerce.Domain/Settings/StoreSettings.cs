using ECommerce.Domain.Common;

namespace ECommerce.Domain.Settings;

public class StoreSettings : ISettings
{
    public string StoreName { get; set; } = "ECommerce Demo Store";

    public string StoreUrl { get; set; } = "https://localhost:5001";

    public string SupportEmail { get; set; } = "support@example.com";

    public string Currency { get; set; } = "USD";

    public string TimeZoneId { get; set; } = "UTC";
}
