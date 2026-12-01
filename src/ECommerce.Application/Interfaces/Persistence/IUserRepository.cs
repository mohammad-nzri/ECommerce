using ECommerce.Domain.Entities;

namespace ECommerce.Application.Interfaces.Persistence;

/// <summary>
/// Sign-in bookkeeping uses targeted atomic updates instead of replacing the user document, so
/// parallel login attempts cannot lose each other's changes.
/// </summary>
public interface IUserRepository : IRepository<User>
{
    /// <summary>
    /// Atomically increments the failed-login counter and returns the updated user, or null when
    /// the user no longer exists.
    /// </summary>
    Task<User?> RecordFailedLoginAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Locks the account until <paramref name="lockoutEndUtc"/> and resets the counter, but only
    /// while the counter is still at or above <paramref name="threshold"/>. Returns true for the
    /// one caller that applied the lock.
    /// </summary>
    Task<bool> TryLockOutAsync(string userId, int threshold, DateTime lockoutEndUtc, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resets the failure counter and records the login, unless the account got locked in the
    /// meantime. <paramref name="newPasswordHash"/> replaces the stored hash when not null.
    /// Returns false when the account is locked.
    /// </summary>
    Task<bool> RecordSuccessfulLoginAsync(string userId, DateTime utcNow, string? newPasswordHash, CancellationToken cancellationToken = default);
}
