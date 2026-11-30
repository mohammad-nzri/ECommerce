using ECommerce.Domain.Entities;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Persistence.Migrations;

public sealed class Migration_1_1_0_OrderStatusIndex : IMigration
{
    public Version Version { get; } = new(1, 1, 0);

    public string Description => "Index orders by status for the admin order list";

    public Task UpAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        return database.GetCollection<Order>(CollectionNames.For<Order>()).Indexes.CreateOneAsync(
            new CreateIndexModel<Order>(Builders<Order>.IndexKeys.Ascending(o => o.Status).Descending(o => o.CreatedOnUtc)),
            cancellationToken: cancellationToken);
    }
}
