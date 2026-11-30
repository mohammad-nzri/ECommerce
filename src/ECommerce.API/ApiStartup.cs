using ECommerce.API.Extensions;
using ECommerce.API.Middleware;
using ECommerce.Web.Common.Modules;
using Serilog;

namespace ECommerce.API;

/// <summary>
/// HTTP concerns of the public REST API: controllers, JWT, Swagger, error handling and rate limiting.
/// </summary>
public sealed class ApiStartup : IStartupPipeline
{
    public int Priority => 1000;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddApiControllers();
        services.AddJwtAuthentication();
        services.AddApiRateLimiting();
        services.AddSwaggerDocumentation();
    }

    public void Configure(WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging();
        app.UseMiddleware<ExceptionHandlingMiddleware>();

        if (app.Environment.IsDevelopment() || app.Configuration.GetValue("Swagger:Enabled", false))
        {
            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/swagger/v1/swagger.json", "ECommerce API v1");
                options.DocumentTitle = "ECommerce API";
                options.EnablePersistAuthorization();
                options.DisplayRequestDuration();
            });
        }

        app.UseWhen(context => context.Request.Path.StartsWithSegments("/api"), api => api.UseStatusCodePages());

        // Fixed culture so decimals bind and render the same way regardless of the server's regional settings.
        app.UseRequestLocalization(options =>
        {
            options.SetDefaultCulture("en-US");
            options.AddSupportedCultures("en-US");
            options.AddSupportedUICultures("en-US");
        });

        app.UseStaticFiles();
        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();
        app.MapHealthChecks("/health");
        app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
    }
}
