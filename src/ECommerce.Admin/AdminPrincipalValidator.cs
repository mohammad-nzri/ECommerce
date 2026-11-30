using System.Security.Claims;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Admin;

/// <summary>
/// Re-checks the signed-in staff member on every admin request, so disabling an account or changing
/// its role takes effect immediately instead of when the cookie expires.
/// </summary>
internal static class AdminPrincipalValidator
{
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = context.Principal?.FindFirstValue(ClaimTypes.Role);
        var services = context.HttpContext.RequestServices;
        var cancellationToken = context.HttpContext.RequestAborted;

        var user = string.IsNullOrEmpty(userId)
            ? null
            : await services.GetRequiredService<IRepository<User>>().GetByIdAsync(userId, cancellationToken);

        var valid = user is { IsActive: true }
            && user.Role.ToString() == role
            && !user.IsLockedOut(services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime)
            && await services.GetRequiredService<IPermissionService>()
                .AuthorizeAsync(Permissions.AccessAdminPanel, user.Role.ToString(), cancellationToken);

        if (!valid)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(AdminDefaults.AuthenticationScheme);
        }
    }
}
