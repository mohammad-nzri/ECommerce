using ECommerce.Domain.Enums;

namespace ECommerce.Domain.Security;

/// <summary>
/// System names of every permission and the roles that receive them on a fresh install.
/// </summary>
public static class Permissions
{
    public const string AccessAdminPanel = "AccessAdminPanel";
    public const string ManageCatalog = "ManageCatalog";
    public const string ManageOrders = "ManageOrders";
    public const string ManageSettings = "ManageSettings";
    public const string PlaceOrders = "PlaceOrders";

    public static IReadOnlyList<PermissionRecord> Defaults { get; } =
    [
        Create(AccessAdminPanel, "Access admin panel", "Admin", UserRole.Admin),
        Create(ManageCatalog, "Manage products and categories", "Catalog", UserRole.Admin),
        Create(ManageOrders, "Manage orders", "Orders", UserRole.Admin),
        Create(ManageSettings, "Manage store settings", "Configuration", UserRole.Admin),
        Create(PlaceOrders, "Use the cart and place orders", "Orders", UserRole.Admin, UserRole.Customer)
    ];

    private static PermissionRecord Create(string systemName, string displayName, string area, params UserRole[] roles) => new()
    {
        SystemName = systemName,
        DisplayName = displayName,
        Area = area,
        AllowedRoles = roles.Select(r => r.ToString()).ToList()
    };
}
