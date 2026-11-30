using System.Security.Claims;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Domain.Enums;
using Microsoft.AspNetCore.Http;

namespace ECommerce.Web.Common.Security;

public sealed class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public CurrentUser(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    private ClaimsPrincipal? Principal => _accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public string? UserId => Find(ClaimTypes.NameIdentifier, "sub");

    public string? Email => Find(ClaimTypes.Email, "email");

    public UserRole? Role =>
        Enum.TryParse<UserRole>(Find(ClaimTypes.Role, "role"), ignoreCase: true, out var role) ? role : null;

    public string? IpAddress => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    private string? Find(params string[] claimTypes)
    {
        if (!IsAuthenticated)
            return null;

        foreach (var type in claimTypes)
        {
            var value = Principal!.FindFirstValue(type);
            if (!string.IsNullOrEmpty(value))
                return value;
        }

        return null;
    }
}
