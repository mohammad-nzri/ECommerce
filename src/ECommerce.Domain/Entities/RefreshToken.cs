namespace ECommerce.Domain.Entities;

/// <summary>
/// A refresh token issued to a user. Only the SHA-256 hash of the token value is stored.
/// </summary>
public class RefreshToken
{
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>
    /// Tokens created by rotating the same login share a family, so a replayed token can revoke the whole chain.
    /// </summary>
    public string FamilyId { get; set; } = string.Empty;

    public DateTime CreatedOnUtc { get; set; }

    public DateTime ExpiresOnUtc { get; set; }

    public DateTime? RevokedOnUtc { get; set; }

    public string? ReplacedByTokenHash { get; set; }

    public string? CreatedByIp { get; set; }

    public bool IsActive(DateTime utcNow) => RevokedOnUtc is null && ExpiresOnUtc > utcNow;
}
