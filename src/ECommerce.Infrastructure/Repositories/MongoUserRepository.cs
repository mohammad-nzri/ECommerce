using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;
using ECommerce.Infrastructure.Persistence;
using MongoDB.Driver;

namespace ECommerce.Infrastructure.Repositories;

public sealed class MongoUserRepository : MongoRepository<User>, IUserRepository
{
    public MongoUserRepository(MongoContext context, MongoSessionContext sessionContext)
        : base(context, sessionContext)
    {
    }

    public async Task<User?> RecordFailedLoginAsync(string userId, CancellationToken cancellationToken = default)
    {
        var filter = Builders<User>.Filter.Eq(u => u.Id, userId);
        var update = Builders<User>.Update.Inc(u => u.FailedLoginAttempts, 1);
        var options = new FindOneAndUpdateOptions<User> { ReturnDocument = ReturnDocument.After };

        return Session is null
            ? await Collection.FindOneAndUpdateAsync(filter, update, options, cancellationToken)
            : await Collection.FindOneAndUpdateAsync(Session, filter, update, options, cancellationToken);
    }

    public async Task<bool> TryLockOutAsync(string userId, int threshold, DateTime lockoutEndUtc, CancellationToken cancellationToken = default)
    {
        var filter = Builders<User>.Filter.Where(u => u.Id == userId && u.FailedLoginAttempts >= threshold);
        var update = Builders<User>.Update
            .Set(u => u.LockoutEndUtc, lockoutEndUtc)
            .Set(u => u.FailedLoginAttempts, 0);

        return (await UpdateOneAsync(filter, update, cancellationToken)).ModifiedCount > 0;
    }

    public async Task<bool> RecordSuccessfulLoginAsync(string userId, DateTime utcNow, string? newPasswordHash, CancellationToken cancellationToken = default)
    {
        var filter = Builders<User>.Filter.Where(u => u.Id == userId && (u.LockoutEndUtc == null || u.LockoutEndUtc <= utcNow));
        var update = Builders<User>.Update
            .Set(u => u.FailedLoginAttempts, 0)
            .Set(u => u.LockoutEndUtc, null)
            .Set(u => u.LastLoginUtc, utcNow);

        if (newPasswordHash is not null)
            update = update.Set(u => u.PasswordHash, newPasswordHash);

        return (await UpdateOneAsync(filter, update, cancellationToken)).MatchedCount > 0;
    }
}
