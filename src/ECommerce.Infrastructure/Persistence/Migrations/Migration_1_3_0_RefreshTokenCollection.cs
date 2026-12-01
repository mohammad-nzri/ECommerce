using ECommerce.Domain.Entities;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Persistence.Migrations;

/// <summary>
/// Moves refresh tokens out of the user document into their own collection. Tokens stored the old
/// way are dropped, so existing API sessions have to sign in again once.
/// </summary>
public sealed class Migration_1_3_0_RefreshTokenCollection : IMigration
{
    private const string LegacyIndexName = "refreshTokens.tokenHash_1";

    public Version Version { get; } = new(1, 3, 0);

    public string Description => "Store refresh tokens in their own collection";

    public async Task UpAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var tokens = database.GetCollection<RefreshToken>(CollectionNames.For<RefreshToken>());
        await tokens.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<RefreshToken>(Builders<RefreshToken>.IndexKeys.Ascending(t => t.TokenHash), new CreateIndexOptions { Unique = true }),
            new CreateIndexModel<RefreshToken>(Builders<RefreshToken>.IndexKeys.Ascending(t => t.FamilyId)),
            new CreateIndexModel<RefreshToken>(Builders<RefreshToken>.IndexKeys.Ascending(t => t.UserId)),
            // Expired tokens are useless, even for reuse detection; let MongoDB remove them.
            new CreateIndexModel<RefreshToken>(Builders<RefreshToken>.IndexKeys.Ascending(t => t.ExpiresOnUtc), new CreateIndexOptions { ExpireAfter = TimeSpan.Zero })
        ], cancellationToken);

        var users = database.GetCollection<BsonDocument>(CollectionNames.For<User>());
        using (var cursor = await users.Indexes.ListAsync(cancellationToken))
        {
            var indexes = await cursor.ToListAsync(cancellationToken);
            if (indexes.Any(i => i["name"].AsString == LegacyIndexName))
                await users.Indexes.DropOneAsync(LegacyIndexName, cancellationToken);
        }

        await users.UpdateManyAsync(
            Builders<BsonDocument>.Filter.Exists("refreshTokens"),
            Builders<BsonDocument>.Update.Unset("refreshTokens"),
            cancellationToken: cancellationToken);
    }
}
