using ECommerce.Application.Interfaces.Caching;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Infrastructure.Caching;
using ECommerce.Infrastructure.Identity;
using ECommerce.Infrastructure.Persistence;
using ECommerce.Infrastructure.Persistence.Migrations;
using ECommerce.Infrastructure.Repositories;
using ECommerce.Infrastructure.Seeding;
using ECommerce.SharedKernel.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure;

public sealed class InfrastructureStartup : IStartupApplication
{
    public int Priority => 0;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.Configure<MongoOptions>(configuration.GetSection(MongoOptions.SectionName));
        services.Configure<CacheOptions>(configuration.GetSection(CacheOptions.SectionName));
        services.AddOptions<SeedOptions>()
            .Bind(configuration.GetSection(SeedOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SeedOptions>, SeedOptionsValidator>();
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .PostConfigure<IHostEnvironment>((options, environment) =>
            {
                // Local development works out of the box without a key in the repository. The key
                // lives only for the lifetime of the process, so tokens stop working after a restart.
                if (environment.IsDevelopment() && string.IsNullOrEmpty(options.SigningKey))
                    options.SigningKey = JwtOptions.EphemeralDevelopmentKey;
            })
            .Validate(o => o.SigningKey.Length >= 32, "Jwt:SigningKey must be at least 32 characters long.")
            .ValidateOnStart();

        services.AddSingleton<MongoContext>();
        services.AddScoped<MongoSessionContext>();
        services.AddScoped<IUnitOfWork, MongoUnitOfWork>();
        services.AddScoped(typeof(IRepository<>), typeof(MongoRepository<>));
        services.AddScoped<IProductRepository, MongoProductRepository>();
        services.AddScoped<IUserRepository, MongoUserRepository>();
        services.AddScoped<IRefreshTokenRepository, MongoRefreshTokenRepository>();
        services.AddScoped<IOrderStatistics, MongoOrderStatistics>();

        services.AddSingleton<ICacheBase, MemoryCacheBase>();

        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        foreach (var migration in typeof(InfrastructureStartup).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IMigration).IsAssignableFrom(t)))
        {
            services.AddScoped(typeof(IMigration), migration);
        }

        services.AddScoped<MigrationRunner>();
        services.AddScoped<DataSeeder>();
        services.AddHostedService<DatabaseInitializer>();

        services.AddHealthChecks().AddCheck<MongoHealthCheck>("mongodb", tags: ["ready"]);
    }
}
