using ECommerce.Application.DTOs.Auth;
using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Application.Mappings;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Settings;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Services;

public sealed class AuthService : IAuthService
{
    private const int MaxStoredRefreshTokens = 10;

    private readonly IRepository<User> _users;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly ISettingService _settingService;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<RefreshTokenRequest> _refreshValidator;
    private readonly TimeProvider _clock;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IRepository<User> users,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        ISettingService settingService,
        ICurrentUser currentUser,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator,
        IValidator<RefreshTokenRequest> refreshValidator,
        TimeProvider clock,
        ILogger<AuthService> logger)
    {
        _users = users;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _settingService = settingService;
        _currentUser = currentUser;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _refreshValidator = refreshValidator;
        _clock = clock;
        _logger = logger;
    }

    private DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var security = await _settingService.LoadAsync<SecuritySettings>(cancellationToken);
        if (!security.AllowRegistration)
            throw new ForbiddenException("Registration is currently disabled.");

        await _registerValidator.ValidateAndThrowAsync(request, cancellationToken);

        var normalizedEmail = User.Normalize(request.Email);
        if (await _users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
            throw new ConflictException("email_taken", "An account with this email already exists.");

        var user = new User
        {
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            FullName = request.FullName.Trim(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            Role = UserRole.Customer,
            CreatedOnUtc = UtcNow
        };

        await _users.InsertAsync(user, cancellationToken);
        _logger.LogInformation("User {UserId} registered", user.Id);

        return (await IssueTokensAsync(user, familyId: null, security, cancellationToken))!;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await VerifyCredentialsAsync(request, cancellationToken);
        var security = await _settingService.LoadAsync<SecuritySettings>(cancellationToken);

        return (await IssueTokensAsync(user, familyId: null, security, cancellationToken))!;
    }

    public async Task<UserDto> ValidateCredentialsAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await VerifyCredentialsAsync(request, cancellationToken);
        await _users.UpdateAsync(user, cancellationToken);
        return user.ToDto();
    }

    public async Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        await _refreshValidator.ValidateAndThrowAsync(request, cancellationToken);

        var hash = _tokenService.HashRefreshToken(request.RefreshToken);
        var user = await _users.FirstOrDefaultAsync(u => u.RefreshTokens.Any(t => t.TokenHash == hash), cancellationToken)
            ?? throw new AuthenticationFailedException("invalid_refresh_token", "The refresh token is invalid.");

        var token = user.RefreshTokens.First(t => t.TokenHash == hash);
        var now = UtcNow;

        if (token.RevokedOnUtc is not null)
        {
            foreach (var related in user.RefreshTokens.Where(t => t.FamilyId == token.FamilyId && t.RevokedOnUtc is null))
                related.RevokedOnUtc = now;

            await _users.UpdateAsync(user, cancellationToken);
            _logger.LogWarning("Revoked refresh token reused for user {UserId}; token family {FamilyId} revoked", user.Id, token.FamilyId);

            throw new AuthenticationFailedException("refresh_token_reused", "The refresh token has already been used.");
        }

        if (token.ExpiresOnUtc <= now)
            throw new AuthenticationFailedException("refresh_token_expired", "The refresh token has expired.");

        if (!user.IsActive)
            throw new AuthenticationFailedException("account_disabled", "This account has been disabled.");

        var security = await _settingService.LoadAsync<SecuritySettings>(cancellationToken);
        token.RevokedOnUtc = now;

        // Only one request may rotate a given token. The write is conditional on the token still being
        // active in the database; a parallel request that already rotated it makes this one a reuse.
        var response = await IssueTokensAsync(user, token.FamilyId, security, cancellationToken, previous: token,
            expectedState: u => u.RefreshTokens.Any(t => t.TokenHash == hash && t.RevokedOnUtc == null));

        if (response is null)
        {
            await RevokeFamilyAsync(user.Id, token.FamilyId, now, cancellationToken);
            _logger.LogWarning("Refresh token for user {UserId} was rotated concurrently; token family {FamilyId} revoked", user.Id, token.FamilyId);
            throw new AuthenticationFailedException("refresh_token_reused", "The refresh token has already been used.");
        }

        return response;
    }

    private async Task RevokeFamilyAsync(string userId, string familyId, DateTime now, CancellationToken cancellationToken)
    {
        var current = await _users.GetByIdAsync(userId, cancellationToken);
        if (current is null)
            return;

        foreach (var related in current.RefreshTokens.Where(t => t.FamilyId == familyId && t.RevokedOnUtc is null))
            related.RevokedOnUtc = now;

        await _users.UpdateAsync(current, cancellationToken);
    }

    public async Task RevokeAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        await _refreshValidator.ValidateAndThrowAsync(request, cancellationToken);

        var hash = _tokenService.HashRefreshToken(request.RefreshToken);
        var user = await _users.FirstOrDefaultAsync(u => u.RefreshTokens.Any(t => t.TokenHash == hash), cancellationToken);
        var token = user?.RefreshTokens.First(t => t.TokenHash == hash);

        if (user is null || token is null || token.RevokedOnUtc is not null)
            return;

        token.RevokedOnUtc = UtcNow;
        await _users.UpdateAsync(user, cancellationToken);
    }

    public async Task<UserDto> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.RequireUserId();
        var user = await _users.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), userId);

        return user.ToDto();
    }

    private async Task<User> VerifyCredentialsAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        await _loginValidator.ValidateAndThrowAsync(request, cancellationToken);

        var normalizedEmail = User.Normalize(request.Email);
        var user = await _users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        var now = UtcNow;

        if (user is null)
            throw InvalidCredentials();

        if (user.IsLockedOut(now))
            throw new AuthenticationFailedException("account_locked", "Too many failed attempts. Try again later.");

        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            var security = await _settingService.LoadAsync<SecuritySettings>(cancellationToken);
            user.FailedLoginAttempts++;

            if (user.FailedLoginAttempts >= security.MaxFailedLoginAttempts)
            {
                user.LockoutEndUtc = now.AddMinutes(security.LockoutMinutes);
                user.FailedLoginAttempts = 0;
                _logger.LogWarning("User {UserId} locked out until {LockoutEnd}", user.Id, user.LockoutEndUtc);
            }

            await _users.UpdateAsync(user, cancellationToken);
            throw InvalidCredentials();
        }

        if (!user.IsActive)
            throw new AuthenticationFailedException("account_disabled", "This account has been disabled.");

        user.FailedLoginAttempts = 0;
        user.LockoutEndUtc = null;
        user.LastLoginUtc = now;

        if (_passwordHasher.NeedsRehash(user.PasswordHash))
            user.PasswordHash = _passwordHasher.Hash(request.Password);

        return user;
    }

    /// <returns>The new tokens, or null when <paramref name="expectedState"/> no longer matched the stored user.</returns>
    private async Task<AuthResponse?> IssueTokensAsync(
        User user,
        string? familyId,
        SecuritySettings security,
        CancellationToken cancellationToken,
        RefreshToken? previous = null,
        System.Linq.Expressions.Expression<Func<User, bool>>? expectedState = null)
    {
        var now = UtcNow;
        var accessToken = _tokenService.CreateAccessToken(user);
        var refreshTokenValue = _tokenService.CreateRefreshToken();

        var refreshToken = new RefreshToken
        {
            TokenHash = _tokenService.HashRefreshToken(refreshTokenValue),
            FamilyId = familyId ?? Guid.NewGuid().ToString("N"),
            CreatedOnUtc = now,
            ExpiresOnUtc = now.AddDays(security.RefreshTokenLifetimeDays),
            CreatedByIp = _currentUser.IpAddress
        };

        if (previous is not null)
            previous.ReplacedByTokenHash = refreshToken.TokenHash;

        user.RefreshTokens.Add(refreshToken);
        PruneRefreshTokens(user, now);

        if (expectedState is null)
            await _users.UpdateAsync(user, cancellationToken);
        else if (!await _users.UpdateAsync(user, expectedState, cancellationToken))
            return null;

        return new AuthResponse
        {
            AccessToken = accessToken.Token,
            AccessTokenExpiresAtUtc = accessToken.ExpiresAtUtc,
            RefreshToken = refreshTokenValue,
            RefreshTokenExpiresAtUtc = refreshToken.ExpiresOnUtc,
            User = user.ToDto()
        };
    }

    /// <summary>
    /// Keeps the user document small: expired tokens are dropped and only the most recent ones are kept.
    /// Revoked tokens that are still within their lifetime stay so reuse can be detected.
    /// </summary>
    private static void PruneRefreshTokens(User user, DateTime now)
    {
        user.RefreshTokens = user.RefreshTokens
            .Where(t => t.ExpiresOnUtc > now)
            .OrderByDescending(t => t.CreatedOnUtc)
            .Take(MaxStoredRefreshTokens)
            .ToList();
    }

    private static AuthenticationFailedException InvalidCredentials() =>
        new("invalid_credentials", "Email or password is incorrect.");
}
