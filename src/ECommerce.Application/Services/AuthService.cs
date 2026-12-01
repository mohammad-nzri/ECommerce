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
    // Compared against when the email is unknown, so a failed login takes about as long whether or
    // not the account exists. Created once, on first use, with the configured hasher.
    private static string? _dummyPasswordHash;

    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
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
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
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
        _refreshTokens = refreshTokens;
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

        return await IssueTokensAsync(user, familyId: null, security, cancellationToken);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await VerifyCredentialsAsync(request, cancellationToken);
        var security = await _settingService.LoadAsync<SecuritySettings>(cancellationToken);

        return await IssueTokensAsync(user, familyId: null, security, cancellationToken);
    }

    public async Task<UserDto> ValidateCredentialsAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await VerifyCredentialsAsync(request, cancellationToken);
        return user.ToDto();
    }

    public async Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        await _refreshValidator.ValidateAndThrowAsync(request, cancellationToken);

        var hash = _tokenService.HashRefreshToken(request.RefreshToken);
        var token = await _refreshTokens.FindByHashAsync(hash, cancellationToken)
            ?? throw new AuthenticationFailedException("invalid_refresh_token", "The refresh token is invalid.");
        var now = UtcNow;

        if (token.RevokedOnUtc is not null)
            throw await ReuseDetectedAsync(token, now, cancellationToken);

        if (token.ExpiresOnUtc <= now)
            throw new AuthenticationFailedException("refresh_token_expired", "The refresh token has expired.");

        var user = await _users.GetByIdAsync(token.UserId, cancellationToken)
            ?? throw new AuthenticationFailedException("invalid_refresh_token", "The refresh token is invalid.");

        if (!user.IsActive)
            throw new AuthenticationFailedException("account_disabled", "This account has been disabled.");

        var security = await _settingService.LoadAsync<SecuritySettings>(cancellationToken);

        // The successor is stored before the old token is retired. If a parallel request rotated
        // the token first, the family revocation below also catches the successor stored here.
        var (response, successor) = CreateTokens(user, token.FamilyId, security);
        await _refreshTokens.InsertAsync(successor, cancellationToken);

        if (!await _refreshTokens.TryRotateAsync(hash, successor.TokenHash, now, cancellationToken))
            throw await ReuseDetectedAsync(token, now, cancellationToken);

        return response;
    }

    public async Task RevokeAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        await _refreshValidator.ValidateAndThrowAsync(request, cancellationToken);

        var hash = _tokenService.HashRefreshToken(request.RefreshToken);
        await _refreshTokens.RevokeAsync(hash, UtcNow, cancellationToken);
    }

    public async Task<UserDto> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.RequireUserId();
        var user = await _users.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), userId);

        return user.ToDto();
    }

    private async Task<AuthenticationFailedException> ReuseDetectedAsync(RefreshToken token, DateTime now, CancellationToken cancellationToken)
    {
        await _refreshTokens.RevokeFamilyAsync(token.FamilyId, now, cancellationToken);
        _logger.LogWarning("Refresh token reused for user {UserId}; token family {FamilyId} revoked", token.UserId, token.FamilyId);
        return new AuthenticationFailedException("refresh_token_reused", "The refresh token has already been used.");
    }

    private async Task<User> VerifyCredentialsAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        await _loginValidator.ValidateAndThrowAsync(request, cancellationToken);

        var normalizedEmail = User.Normalize(request.Email);
        var user = await _users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        var now = UtcNow;

        if (user is null)
        {
            _passwordHasher.Verify(request.Password, DummyPasswordHash());
            throw InvalidCredentials();
        }

        var passwordMatches = _passwordHasher.Verify(request.Password, user.PasswordHash);

        // A locked account only says so to someone who knows the password; guessers keep getting
        // the generic answer and do not extend the lockout.
        if (user.IsLockedOut(now))
            throw passwordMatches ? AccountLocked() : InvalidCredentials();

        if (!passwordMatches)
        {
            await RecordFailedLoginAsync(user, now, cancellationToken);
            throw InvalidCredentials();
        }

        if (!user.IsActive)
            throw new AuthenticationFailedException("account_disabled", "This account has been disabled.");

        var newHash = _passwordHasher.NeedsRehash(user.PasswordHash) ? _passwordHasher.Hash(request.Password) : null;

        // Conditional on the account not having been locked by parallel failures since it was read.
        if (!await _users.RecordSuccessfulLoginAsync(user.Id, now, newHash, cancellationToken))
            throw AccountLocked();

        user.FailedLoginAttempts = 0;
        user.LockoutEndUtc = null;
        user.LastLoginUtc = now;
        if (newHash is not null)
            user.PasswordHash = newHash;

        return user;
    }

    private async Task RecordFailedLoginAsync(User user, DateTime now, CancellationToken cancellationToken)
    {
        var security = await _settingService.LoadAsync<SecuritySettings>(cancellationToken);
        var updated = await _users.RecordFailedLoginAsync(user.Id, cancellationToken);

        if (updated is null || updated.FailedLoginAttempts < security.MaxFailedLoginAttempts)
            return;

        var lockoutEnd = now.AddMinutes(security.LockoutMinutes);
        if (await _users.TryLockOutAsync(user.Id, security.MaxFailedLoginAttempts, lockoutEnd, cancellationToken))
            _logger.LogWarning("User {UserId} locked out until {LockoutEnd}", user.Id, lockoutEnd);
    }

    private string DummyPasswordHash() =>
        LazyInitializer.EnsureInitialized(ref _dummyPasswordHash, () => _passwordHasher.Hash(Guid.NewGuid().ToString("N")));

    private async Task<AuthResponse> IssueTokensAsync(User user, string? familyId, SecuritySettings security, CancellationToken cancellationToken)
    {
        var (response, refreshToken) = CreateTokens(user, familyId, security);
        await _refreshTokens.InsertAsync(refreshToken, cancellationToken);
        return response;
    }

    private (AuthResponse Response, RefreshToken Token) CreateTokens(User user, string? familyId, SecuritySettings security)
    {
        var now = UtcNow;
        var accessToken = _tokenService.CreateAccessToken(user);
        var refreshTokenValue = _tokenService.CreateRefreshToken();

        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = _tokenService.HashRefreshToken(refreshTokenValue),
            FamilyId = familyId ?? Guid.NewGuid().ToString("N"),
            CreatedOnUtc = now,
            ExpiresOnUtc = now.AddDays(security.RefreshTokenLifetimeDays),
            CreatedByIp = _currentUser.IpAddress
        };

        var response = new AuthResponse
        {
            AccessToken = accessToken.Token,
            AccessTokenExpiresAtUtc = accessToken.ExpiresAtUtc,
            RefreshToken = refreshTokenValue,
            RefreshTokenExpiresAtUtc = refreshToken.ExpiresOnUtc,
            User = user.ToDto()
        };

        return (response, refreshToken);
    }

    private static AuthenticationFailedException InvalidCredentials() =>
        new("invalid_credentials", "Email or password is incorrect.");

    private static AuthenticationFailedException AccountLocked() =>
        new("account_locked", "Too many failed attempts. Try again later.");
}
