using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ECommerce.Admin.Tabs;

/// <summary>
/// Adds tabs to an admin tab strip without editing the view that declares it. Plugins implement this
/// and register it from their own startup module.
/// </summary>
public interface IAdminTabProvider
{
    /// <param name="tabStripName">The <c>name</c> attribute of the <c>admin-tabstrip</c> being rendered.</param>
    /// <param name="model">The model of the page, e.g. the product being edited.</param>
    IEnumerable<AdminTab> GetTabs(string tabStripName, object? model);
}

/// <summary>
/// A tab contributed by an <see cref="IAdminTabProvider"/>. The content comes from a view component
/// or a partial view.
/// </summary>
public sealed record AdminTab(string Id, string Title)
{
    /// <summary>
    /// Position among the tabs. Tabs declared in markup are numbered 10, 20, 30...
    /// </summary>
    public int Order { get; init; } = 1000;

    public string? ViewComponent { get; init; }

    public object? Arguments { get; init; }

    public string? Partial { get; init; }

    public object? Model { get; init; }
}

internal static class TabProviderRegistration
{
    public static void Scan<TService>(this IServiceCollection services, Assembly assembly)
    {
        foreach (var type in assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(TService).IsAssignableFrom(t)))
            services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(TService), type));
    }
}
