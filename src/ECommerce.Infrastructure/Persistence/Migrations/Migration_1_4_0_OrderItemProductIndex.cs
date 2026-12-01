using ECommerce.Domain.Entities;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Persistence.Migrations;

public sealed class Migration_1_4_0_OrderItemProductIndex : IMigration
{
    public Version Version { get; } = new(1, 4, 0);

    public string Description => "Index orders by the products they contain for the product sales figures";

    public Task UpAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        return database.GetCollection<Order>(CollectionNames.For<Order>()).Indexes.CreateOneAsync(
            new CreateIndexModel<Order>(Builders<Order>.IndexKeys.Ascending("items.productId")),
            cancellationToken: cancellationToken);
    }
}
