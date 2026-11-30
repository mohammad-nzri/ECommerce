using ECommerce.Domain.Security;
using ECommerce.Domain.Settings;

namespace ECommerce.Admin.Areas.Admin.Models;

/// <summary>
/// All settings groups edited on the single settings page, one tab per group.
/// </summary>
public sealed class SettingsModel
{
    public StoreSettings General { get; set; } = new();

    public CatalogSettings Catalog { get; set; } = new();

    public OrderSettings Orders { get; set; } = new();

    public SecuritySettings Security { get; set; } = new();

    public IReadOnlyList<PermissionRecord> Permissions { get; set; } = [];
}
