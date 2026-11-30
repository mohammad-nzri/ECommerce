using ECommerce.Domain.Entities;

namespace ECommerce.Application.Interfaces.Security;

public sealed record AccessToken(string Token, DateTime ExpiresAtUtc);

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);

    /// <summary>
    /// Creates a new opaque refresh token value. Only its hash should be persisted.
    /// </summary>
    string CreateRefreshToken();

    string HashRefreshToken(string refreshToken);
}
