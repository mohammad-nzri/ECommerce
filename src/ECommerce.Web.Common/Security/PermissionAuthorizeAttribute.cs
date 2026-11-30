using Microsoft.AspNetCore.Authorization;

namespace ECommerce.Web.Common.Security;

/// <summary>
/// Requires the caller's role to be granted <paramref name="permission"/> in the permission records.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class PermissionAuthorizeAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "Permission:";

    public PermissionAuthorizeAttribute(string permission)
    {
        Permission = permission;
        Policy = PolicyPrefix + permission;
    }

    public string Permission { get; }
}
