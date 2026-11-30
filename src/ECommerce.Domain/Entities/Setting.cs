using ECommerce.Domain.Common;

namespace ECommerce.Domain.Entities;

/// <summary>
/// One settings group serialized as JSON, keyed by the settings type name.
/// </summary>
public class Setting : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;
}
