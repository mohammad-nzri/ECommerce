using ECommerce.Application.DTOs.Auth;

namespace ECommerce.Application.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exchanges a refresh token for a new token pair. The presented token is revoked; presenting it
    /// again revokes every token that descends from the same login.
    /// </summary>
    Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);

    Task RevokeAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);

    Task<UserDto> GetCurrentUserAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies credentials without issuing tokens. Used by the cookie-based admin sign-in.
    /// </summary>
    Task<UserDto> ValidateCredentialsAsync(LoginRequest request, CancellationToken cancellationToken = default);
}
