using ECommerce.Infrastructure.Persistence.Migrations;
using ECommerce.Infrastructure.Seeding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure.Persistence;

/// <summary>
/// Brings the database up to date before the server starts accepting requests.
/// </summary>
public sealed class DatabaseInitializer : IHostedLifecycleService
{
    private readonly IServiceProvider _services;
    private readonly IOptions<SeedOptions> _seedOptions;
    private readonly ILogger<DatabaseInitializer> _logger;

    public DatabaseInitializer(IServiceProvider services, IOptions<SeedOptions> seedOptions, ILogger<DatabaseInitializer> logger)
    {
        _services = services;
        _seedOptions = seedOptions;
        _logger = logger;
    }

    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        var context = _services.GetRequiredService<MongoContext>();
        var transactions = await context.DetectTransactionSupportAsync(cancellationToken);
        _logger.LogInformation("MongoDB connected; multi-document transactions {State}", transactions ? "enabled" : "disabled");

        if (!_seedOptions.Value.InitializeDatabase)
            return;

        using var scope = _services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<MigrationRunner>().RunAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync(cancellationToken);
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
