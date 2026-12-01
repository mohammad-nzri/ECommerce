using ECommerce.Admin;
using ECommerce.API;
using ECommerce.Application;
using ECommerce.Infrastructure;
using ECommerce.Infrastructure.Logging;
using ECommerce.Web.Common;
using ECommerce.Web.Common.Modules;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.AddSerilogLogging();
    // Each module registers its own services; the priority decides the order (infrastructure first,
    // the API pipeline that maps the endpoints last).
    builder.AddApplicationModules(
        new InfrastructureStartup(),
        new ApplicationStartup(),
        new WebCommonStartup(),
        new AdminStartup(),
        new ApiStartup());

    var app = builder.Build();
    app.UseApplicationModules();

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>
/// Exposed for WebApplicationFactory in the integration tests.
/// </summary>
public partial class Program;
