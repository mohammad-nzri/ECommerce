using ECommerce.Application.Interfaces.Persistence;
using Microsoft.Extensions.Logging;

namespace ECommerce.Infrastructure.Persistence.Migrations;

public sealed class MigrationRunner
{
    private readonly IEnumerable<IMigration> _migrations;
    private readonly IRepository<MigrationRecord> _records;
    private readonly MongoContext _context;
    private readonly TimeProvider _clock;
    private readonly ILogger<MigrationRunner> _logger;

    public MigrationRunner(
        IEnumerable<IMigration> migrations,
        IRepository<MigrationRecord> records,
        MongoContext context,
        TimeProvider clock,
        ILogger<MigrationRunner> logger)
    {
        _migrations = migrations;
        _records = records;
        _context = context;
        _clock = clock;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var applied = (await _records.GetAllAsync(cancellationToken)).Select(r => r.Version).ToHashSet();

        foreach (var migration in _migrations.OrderBy(m => m.Version))
        {
            var version = migration.Version.ToString();
            if (applied.Contains(version))
                continue;

            _logger.LogInformation("Applying migration {Version}: {Description}", version, migration.Description);
            await migration.UpAsync(_context.Database, cancellationToken);

            await _records.InsertAsync(new MigrationRecord
            {
                Version = version,
                Description = migration.Description,
                CreatedOnUtc = _clock.GetUtcNow().UtcDateTime
            }, cancellationToken);
        }
    }
}
