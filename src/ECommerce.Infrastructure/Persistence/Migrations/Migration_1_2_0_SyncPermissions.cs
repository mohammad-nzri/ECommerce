using ECommerce.Domain.Security;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Persistence.Migrations;

/// <summary>
/// Adds permissions that don't exist yet without touching roles an administrator already changed.
/// </summary>
public sealed class Migration_1_2_0_SyncPermissions : IMigration
{
    private readonly TimeProvider _clock;

    public Migration_1_2_0_SyncPermissions(TimeProvider clock)
    {
        _clock = clock;
    }

    public Version Version { get; } = new(1, 2, 0);

    public string Description => "Create default permission records";

    public async Task UpAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var collection = database.GetCollection<PermissionRecord>(CollectionNames.For<PermissionRecord>());
        var existing = await collection.Find(FilterDefinition<PermissionRecord>.Empty)
            .Project(p => p.SystemName)
            .ToListAsync(cancellationToken);

        var missing = Permissions.Defaults
            .Where(p => !existing.Contains(p.SystemName))
            .Select(p => new PermissionRecord
            {
                Id = MongoDB.Bson.ObjectId.GenerateNewId().ToString(),
                SystemName = p.SystemName,
                DisplayName = p.DisplayName,
                Area = p.Area,
                AllowedRoles = [.. p.AllowedRoles],
                CreatedOnUtc = _clock.GetUtcNow().UtcDateTime
            })
            .ToList();

        if (missing.Count > 0)
            await collection.InsertManyAsync(missing, cancellationToken: cancellationToken);
    }
}
