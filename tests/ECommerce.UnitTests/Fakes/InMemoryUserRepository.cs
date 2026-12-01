using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;

namespace ECommerce.UnitTests.Fakes;

public sealed class InMemoryUserRepository : InMemoryRepository<User>, IUserRepository
{
    public Task<User?> RecordFailedLoginAsync(string userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Mutate(userId, user =>
        {
            user.FailedLoginAttempts++;
            return true;
        }));

    public Task<bool> TryLockOutAsync(string userId, int threshold, DateTime lockoutEndUtc, CancellationToken cancellationToken = default) =>
        Task.FromResult(Mutate(userId, user =>
        {
            if (user.FailedLoginAttempts < threshold)
                return false;
            user.LockoutEndUtc = lockoutEndUtc;
            user.FailedLoginAttempts = 0;
            return true;
        }) is not null);

    public Task<bool> RecordSuccessfulLoginAsync(string userId, DateTime utcNow, string? newPasswordHash, CancellationToken cancellationToken = default) =>
        Task.FromResult(Mutate(userId, user =>
        {
            if (user.IsLockedOut(utcNow))
                return false;
            user.FailedLoginAttempts = 0;
            user.LockoutEndUtc = null;
            user.LastLoginUtc = utcNow;
            if (newPasswordHash is not null)
                user.PasswordHash = newPasswordHash;
            return true;
        }) is not null);
}
