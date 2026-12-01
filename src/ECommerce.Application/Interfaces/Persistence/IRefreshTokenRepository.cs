using ECommerce.Domain.Entities;

namespace ECommerce.Application.Interfaces.Persistence;

/// <summary>
/// Refresh tokens live in their own collection. Every state change is a single atomic update on
/// one token (or one family), so logins, refreshes and logouts running in parallel cannot undo
/// each other.
/// </summary>
public interface IRefreshTokenRepository : IRepository<RefreshToken>
{
    Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks the token as used and replaced, but only if it is still active. Returns false when it
    /// was already revoked or has expired, which the caller must treat as reuse.
    /// </summary>
    Task<bool> TryRotateAsync(string tokenHash, string replacedByTokenHash, DateTime utcNow, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes one token. Returns false when it did not exist or was already revoked.
    /// </summary>
    Task<bool> RevokeAsync(string tokenHash, DateTime utcNow, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes every still-active token of a family.
    /// </summary>
    Task RevokeFamilyAsync(string familyId, DateTime utcNow, CancellationToken cancellationToken = default);
}
