using ECommerce.Domain.Entities;
using ECommerce.Domain.Security;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Persistence.Migrations;

public sealed class Migration_1_0_0_CreateIndexes : IMigration
{
    public Version Version { get; } = new(1, 0, 0);

    public string Description => "Create collections and indexes";

    public async Task UpAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var unique = new CreateIndexOptions { Unique = true };

        await database.GetCollection<User>(CollectionNames.For<User>()).Indexes.CreateManyAsync(
        [
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(u => u.NormalizedEmail), unique),
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending("refreshTokens.tokenHash"))
        ], cancellationToken);

        await database.GetCollection<Category>(CollectionNames.For<Category>()).Indexes.CreateManyAsync(
        [
            new CreateIndexModel<Category>(Builders<Category>.IndexKeys.Ascending(c => c.Slug), unique),
            new CreateIndexModel<Category>(Builders<Category>.IndexKeys.Ascending(c => c.ParentCategoryId))
        ], cancellationToken);

        await database.GetCollection<Product>(CollectionNames.For<Product>()).Indexes.CreateManyAsync(
        [
            new CreateIndexModel<Product>(Builders<Product>.IndexKeys.Ascending(p => p.Sku), unique),
            new CreateIndexModel<Product>(Builders<Product>.IndexKeys.Ascending(p => p.Slug), unique),
            new CreateIndexModel<Product>(Builders<Product>.IndexKeys.Ascending(p => p.CategoryId).Ascending(p => p.Price)),
            new CreateIndexModel<Product>(Builders<Product>.IndexKeys.Ascending(p => p.Published).Descending(p => p.CreatedOnUtc))
        ], cancellationToken);

        await database.GetCollection<Cart>(CollectionNames.For<Cart>()).Indexes.CreateOneAsync(
            new CreateIndexModel<Cart>(Builders<Cart>.IndexKeys.Ascending(c => c.UserId), unique),
            cancellationToken: cancellationToken);

        await database.GetCollection<Order>(CollectionNames.For<Order>()).Indexes.CreateManyAsync(
        [
            // Makes POST /api/orders idempotent even when two retries arrive at the same time.
            new CreateIndexModel<Order>(
                Builders<Order>.IndexKeys.Ascending(o => o.UserId).Ascending(o => o.IdempotencyKey),
                new CreateIndexOptions { Unique = true, Name = "ux_orders_user_idempotency_key" }),
            new CreateIndexModel<Order>(Builders<Order>.IndexKeys.Ascending(o => o.OrderNumber), unique),
            new CreateIndexModel<Order>(Builders<Order>.IndexKeys.Ascending(o => o.UserId).Descending(o => o.CreatedOnUtc))
        ], cancellationToken);

        await database.GetCollection<Setting>(CollectionNames.For<Setting>()).Indexes.CreateOneAsync(
            new CreateIndexModel<Setting>(Builders<Setting>.IndexKeys.Ascending(s => s.Name), unique),
            cancellationToken: cancellationToken);

        await database.GetCollection<PermissionRecord>(CollectionNames.For<PermissionRecord>()).Indexes.CreateOneAsync(
            new CreateIndexModel<PermissionRecord>(Builders<PermissionRecord>.IndexKeys.Ascending(p => p.SystemName), unique),
            cancellationToken: cancellationToken);
    }
}
