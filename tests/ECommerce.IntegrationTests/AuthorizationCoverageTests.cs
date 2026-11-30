using System.Reflection;
using ECommerce.Admin.Areas.Admin.Controllers;
using ECommerce.API.Controllers;
using ECommerce.Web.Common.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace ECommerce.IntegrationTests;

/// <summary>
/// Guards against a new controller or action shipping without authorization.
/// </summary>
public class AuthorizationCoverageTests
{
    private static readonly string[] AnonymousAuthActions = ["Register", "Login", "Refresh", "Logout"];

    private static IEnumerable<Type> ControllersIn(Assembly assembly) =>
        assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t));

    private static IEnumerable<MethodInfo> ActionsOf(Type controller) =>
        controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

    private static bool HasAuthorize(MemberInfo member) => member.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any();

    private static bool AllowsAnonymous(MemberInfo member) => member.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any();

    [Fact]
    public void Every_admin_controller_derives_from_the_secured_base()
    {
        var controllers = ControllersIn(typeof(BaseAdminController).Assembly).ToList();

        controllers.Should().NotBeEmpty();
        controllers.Should().OnlyContain(c => c.IsSubclassOf(typeof(BaseAdminController)));

        var baseAttributes = typeof(BaseAdminController).GetCustomAttributes<AuthorizeAttribute>().ToList();
        baseAttributes.Should().Contain(a => a.AuthenticationSchemes == ECommerce.Admin.AdminDefaults.AuthenticationScheme);
        baseAttributes.OfType<PermissionAuthorizeAttribute>().Should().ContainSingle();
    }

    [Fact]
    public void Only_sign_in_actions_are_anonymous_in_the_admin_area()
    {
        var anonymous = ControllersIn(typeof(BaseAdminController).Assembly)
            .SelectMany(c => ActionsOf(c).Where(AllowsAnonymous).Select(a => $"{c.Name}.{a.Name}"))
            .Distinct()
            .ToList();

        anonymous.Should().BeSubsetOf(["AccountController.Login", "AccountController.AccessDenied"]);
        typeof(AccountController).GetCustomAttributes<AllowAnonymousAttribute>().Should().BeEmpty();
    }

    [Theory]
    [InlineData(typeof(ProductController), "ManageCatalog")]
    [InlineData(typeof(CategoryController), "ManageCatalog")]
    [InlineData(typeof(OrderController), "ManageOrders")]
    [InlineData(typeof(SettingController), "ManageSettings")]
    public void Admin_sections_require_their_permission(Type controller, string permission)
    {
        controller.GetCustomAttributes<PermissionAuthorizeAttribute>(inherit: false)
            .Should().Contain(a => a.Policy!.EndsWith(permission, StringComparison.Ordinal));
    }

    [Fact]
    public void Every_api_write_requires_authorization()
    {
        var unprotected = ControllersIn(typeof(ProductsController).Assembly)
            .SelectMany(controller => ActionsOf(controller).Select(action => (controller, action)))
            .Where(x => !x.action.GetCustomAttributes<HttpGetAttribute>().Any())
            .Where(x => !(x.controller == typeof(AuthController) && AnonymousAuthActions.Contains(x.action.Name)))
            .Where(x => AllowsAnonymous(x.action) || !(HasAuthorize(x.action) || HasAuthorize(x.controller)))
            .Select(x => $"{x.controller.Name}.{x.action.Name}")
            .ToList();

        unprotected.Should().BeEmpty();
    }
}
