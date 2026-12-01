using ECommerce.Admin.Tabs;
using ECommerce.Web.Common.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Admin;

/// <summary>
/// The Razor admin panel: cookie sign-in for staff, MVC views and the extensible tab strip.
/// </summary>
public sealed class AdminStartup : IStartupPipeline
{
    public int Priority => 500;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllersWithViews();

        services.AddAuthentication()
            .AddCookie(AdminDefaults.AuthenticationScheme, options =>
            {
                options.LoginPath = "/admin/account/login";
                options.LogoutPath = "/admin/account/logout";
                options.AccessDeniedPath = "/admin/account/accessdenied";
                options.Cookie.Name = AdminDefaults.CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Strict;
                options.Cookie.Path = "/admin";
                // Secure whenever the request is HTTPS. Behind a TLS-terminating proxy, enable
                // ReverseProxy:Enabled so the forwarded scheme is honoured.
                options.Cookie.SecurePolicy = Microsoft.AspNetCore.Http.CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = true;
                options.Events.OnValidatePrincipal = AdminPrincipalValidator.ValidateAsync;
            });

        services.Scan<IAdminTabProvider>(typeof(AdminStartup).Assembly);
    }

    public void Configure(WebApplication app)
    {
        app.UseWhen(
            context => context.Request.Path.StartsWithSegments("/admin"),
            admin => admin.UseExceptionHandler("/admin/home/error"));

        app.MapAreaControllerRoute(
            name: "admin",
            areaName: AdminDefaults.AreaName,
            pattern: "admin/{controller=Home}/{action=Index}/{id?}");
    }
}
