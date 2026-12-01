using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;
using ECommerce.Infrastructure.Persistence;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Repositories;

public sealed class MongoRefreshTokenRepository : MongoRepository<RefreshToken>, IRefreshTokenRepository
{
    public MongoRefreshTokenRepository(MongoContext context, MongoSessionContext sessionContext)
        : base(context, sessionContext)
    {
    }

    public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public async Task<bool> TryRotateAsync(string tokenHash, string replacedByTokenHash, DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var filter = Builders<RefreshToken>.Filter.Where(t => t.TokenHash == tokenHash && t.RevokedOnUtc == null && t.ExpiresOnUtc > utcNow);
        var update = Builders<RefreshToken>.Update
            .Set(t => t.RevokedOnUtc, utcNow)
            .Set(t => t.ReplacedByTokenHash, replacedByTokenHash);

        return (await UpdateOneAsync(filter, update, cancellationToken)).ModifiedCount > 0;
    }

    public async Task<bool> RevokeAsync(string tokenHash, DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var filter = Builders<RefreshToken>.Filter.Where(t => t.TokenHash == tokenHash && t.RevokedOnUtc == null);
        var update = Builders<RefreshToken>.Update.Set(t => t.RevokedOnUtc, utcNow);

        return (await UpdateOneAsync(filter, update, cancellationToken)).ModifiedCount > 0;
    }

    public Task RevokeFamilyAsync(string familyId, DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var filter = Builders<RefreshToken>.Filter.Where(t => t.FamilyId == familyId && t.RevokedOnUtc == null);
        var update = Builders<RefreshToken>.Update.Set(t => t.RevokedOnUtc, utcNow);

        return Session is null
            ? Collection.UpdateManyAsync(filter, update, cancellationToken: cancellationToken)
            : Collection.UpdateManyAsync(Session, filter, update, cancellationToken: cancellationToken);
    }
}
