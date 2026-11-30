using ECommerce.Domain.Common;

namespace ECommerce.Domain.Security;

public class PermissionRecord : BaseEntity
{
    public string SystemName { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Area { get; set; } = string.Empty;

    public List<string> AllowedRoles { get; set; } = [];
}
