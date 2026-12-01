using ECommerce.SharedKernel.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ECommerce.Web.Common.Modules;

/// <summary>
/// Runs the given <see cref="IStartupApplication"/> modules in priority order. The host lists its
/// modules explicitly, so what is loaded is visible in <c>Program.cs</c> and does not depend on which
/// assemblies happen to sit in the output folder.
/// </summary>
public static class ModuleLoader
{
    public static WebApplicationBuilder AddApplicationModules(this WebApplicationBuilder builder, params IStartupApplication[] modules)
    {
        var ordered = Order(modules);

        foreach (var module in ordered)
            module.ConfigureServices(builder.Services, builder.Configuration);

        builder.Services.AddSingleton(new LoadedModules(ordered));
        return builder;
    }

    public static WebApplication UseApplicationModules(this WebApplication app)
    {
        var modules = app.Services.GetRequiredService<LoadedModules>();
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ModuleLoader));

        foreach (var module in modules.Items)
        {
            logger.LogDebug("Configuring module {Module} (priority {Priority})", module.GetType().Name, module.Priority);
            if (module is IStartupPipeline pipeline)
                pipeline.Configure(app);
        }

        return app;
    }

    internal static IReadOnlyList<IStartupApplication> Order(IEnumerable<IStartupApplication> modules)
    {
        var list = modules.ToList();
        var duplicate = list.GroupBy(m => m.GetType()).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
            throw new InvalidOperationException($"Module {duplicate.Key.Name} is registered more than once.");

        return list
            .OrderBy(m => m.Priority)
            .ThenBy(m => m.GetType().FullName, StringComparer.Ordinal)
            .ToList();
    }

    private sealed record LoadedModules(IReadOnlyList<IStartupApplication> Items);
}
