namespace ECommerce.Application.Interfaces.Caching;

public static class CacheKeys
{
    public const string ProductPrefix = "ecommerce.product.";
    public const string ProductById = "ecommerce.product.id.{0}";

    public const string CategoryPrefix = "ecommerce.category.";
    public const string CategoriesAll = "ecommerce.category.all";

    public const string SettingPrefix = "ecommerce.setting.";
    public const string Setting = "ecommerce.setting.{0}";

    public const string PermissionPrefix = "ecommerce.permission.";
    public const string PermissionsAll = "ecommerce.permission.all";

    public static string ForProduct(string id) => string.Format(System.Globalization.CultureInfo.InvariantCulture, ProductById, id);

    public static string ForSetting(string name) => string.Format(System.Globalization.CultureInfo.InvariantCulture, Setting, name);
}
