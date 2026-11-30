using MongoDB.Driver;

namespace ECommerce.Infrastructure.Persistence.Migrations;

/// <summary>
/// A one-off database upgrade. Applied once, in version order, and recorded in the migrations collection.
/// </summary>
public interface IMigration
{
    Version Version { get; }

    string Description { get; }

    Task UpAsync(IMongoDatabase database, CancellationToken cancellationToken);
}
