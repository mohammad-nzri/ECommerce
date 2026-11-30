using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Application.Services;
using ECommerce.SharedKernel.Mediator;
using ECommerce.SharedKernel.Modules;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ECommerce.Application;

public sealed class ApplicationStartup : IStartupApplication
{
    public int Priority => 100;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddMediator(typeof(ApplicationStartup).Assembly);
        services.AddValidatorsFromAssemblyContaining<ApplicationStartup>(ServiceLifetime.Scoped);

        services.AddScoped<ISettingService, SettingService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IDashboardService, DashboardService>();
    }
}
