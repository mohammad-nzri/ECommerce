using ECommerce.Application.DTOs.Auth;
using ECommerce.Application.Services;
using ECommerce.Application.Validators;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Exceptions;
using ECommerce.Domain.Settings;
using ECommerce.Infrastructure.Identity;
using ECommerce.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ECommerce.UnitTests.Application;

public class AuthServiceTests
{
    private readonly InMemoryUserRepository _users = new();
    private readonly InMemoryRefreshTokenRepository _tokens = new();
    private readonly CountingPasswordHasher _hasher = new();
    private readonly FakeSettingService _settings = new();
    private readonly FakeTimeProvider _clock = new();

    private AuthService CreateService()
    {
        var jwt = Options.Create(new JwtOptions { SigningKey = new string('k', 48) });
        return new AuthService(
            _users,
            _tokens,
            _hasher,
            new JwtTokenService(jwt, _clock),
            _settings,
            new FakeCurrentUser(),
            new RegisterRequestValidator(_settings),
            new LoginRequestValidator(),
            new RefreshTokenRequestValidator(),
            _clock,
            NullLogger<AuthService>.Instance);
    }

    private static RegisterRequest Registration(string email = "Jane@Example.com") =>
        new() { Email = email, Password = "Passw0rdX", FullName = "Jane Doe" };

    [Fact]
    public async Task Register_issues_tokens_and_normalizes_email()
    {
        var response = await CreateService().RegisterAsync(Registration());

        response.AccessToken.Should().NotBeNullOrEmpty();
        response.RefreshToken.Should().NotBeNullOrEmpty();
        _users.Documents.Single().NormalizedEmail.Should().Be("jane@example.com");
        _tokens.Documents.Single().TokenHash.Should().NotBe(response.RefreshToken);
        _tokens.Documents.Single().UserId.Should().Be(_users.Documents.Single().Id);
    }

    [Fact]
    public async Task Register_rejects_duplicate_email_case_insensitively()
    {
        var service = CreateService();
        await service.RegisterAsync(Registration());

        var act = () => service.RegisterAsync(Registration("JANE@example.com"));

        (await act.Should().ThrowAsync<ConflictException>()).Which.Code.Should().Be("email_taken");
    }

    [Fact]
    public async Task Register_respects_the_registration_switch()
    {
        _settings.Get<SecuritySettings>().AllowRegistration = false;

        var act = () => CreateService().RegisterAsync(Registration());

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task Account_locks_after_too_many_failed_logins()
    {
        _settings.Get<SecuritySettings>().MaxFailedLoginAttempts = 3;
        var service = CreateService();
        await service.RegisterAsync(Registration());
        var wrong = new LoginRequest { Email = "jane@example.com", Password = "wrong-password" };

        for (var i = 0; i < 3; i++)
            await FluentActions.Awaiting(() => service.LoginAsync(wrong)).Should().ThrowAsync<AuthenticationFailedException>();

        var act = () => service.LoginAsync(new LoginRequest { Email = "jane@example.com", Password = "Passw0rdX" });
        (await act.Should().ThrowAsync<AuthenticationFailedException>()).Which.Code.Should().Be("account_locked");

        _clock.Advance(TimeSpan.FromMinutes(16));
        var response = await service.LoginAsync(new LoginRequest { Email = "jane@example.com", Password = "Passw0rdX" });
        response.User.Email.Should().Be("Jane@Example.com");
    }

    [Fact]
    public async Task Refresh_rotates_the_token()
    {
        var service = CreateService();
        var registered = await service.RegisterAsync(Registration());

        var refreshed = await service.RefreshAsync(new RefreshTokenRequest { RefreshToken = registered.RefreshToken });

        refreshed.RefreshToken.Should().NotBe(registered.RefreshToken);
        var tokens = _tokens.Documents;
        tokens.Should().HaveCount(2);
        tokens.Should().ContainSingle(t => t.RevokedOnUtc == null);
        tokens.Select(t => t.FamilyId).Distinct().Should().ContainSingle();
    }

    [Fact]
    public async Task Reusing_a_rotated_token_revokes_the_whole_family()
    {
        var service = CreateService();
        var registered = await service.RegisterAsync(Registration());
        var refreshed = await service.RefreshAsync(new RefreshTokenRequest { RefreshToken = registered.RefreshToken });

        var reuse = () => service.RefreshAsync(new RefreshTokenRequest { RefreshToken = registered.RefreshToken });
        (await reuse.Should().ThrowAsync<AuthenticationFailedException>()).Which.Code.Should().Be("refresh_token_reused");

        var stolen = () => service.RefreshAsync(new RefreshTokenRequest { RefreshToken = refreshed.RefreshToken });
        await stolen.Should().ThrowAsync<AuthenticationFailedException>();
        _tokens.Documents.Should().OnlyContain(t => t.RevokedOnUtc != null);
    }

    [Fact]
    public async Task Expired_refresh_token_is_rejected()
    {
        var service = CreateService();
        var registered = await service.RegisterAsync(Registration());
        _clock.Advance(TimeSpan.FromDays(15));

        var act = () => service.RefreshAsync(new RefreshTokenRequest { RefreshToken = registered.RefreshToken });

        (await act.Should().ThrowAsync<AuthenticationFailedException>()).Which.Code.Should().Be("refresh_token_expired");
    }

    [Fact]
    public async Task Login_upgrades_a_weak_password_hash()
    {
        var service = CreateService();
        await service.RegisterAsync(Registration());
        var user = _users.Documents.Single();
        user.PasswordHash = BCrypt.Net.BCrypt.EnhancedHashPassword("Passw0rdX", 10);
        await _users.UpdateAsync(user);

        await service.LoginAsync(new LoginRequest { Email = "jane@example.com", Password = "Passw0rdX" });

        var stored = _users.Documents.Single().PasswordHash;
        stored.Should().NotBe(user.PasswordHash);
        new BCryptPasswordHasher().NeedsRehash(stored).Should().BeFalse();
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var service = CreateService();
        var registered = await service.RegisterAsync(Registration());

        await service.RevokeAsync(new RefreshTokenRequest { RefreshToken = registered.RefreshToken });

        var act = () => service.RefreshAsync(new RefreshTokenRequest { RefreshToken = registered.RefreshToken });
        await act.Should().ThrowAsync<AuthenticationFailedException>();
    }

    [Fact]
    public async Task Refresh_tokens_are_stored_as_hashes_only()
    {
        var registered = await CreateService().RegisterAsync(Registration());

        var stored = _tokens.Documents.Single();
        stored.TokenHash.Should().NotContain(registered.RefreshToken);
        stored.TokenHash.Should().MatchRegex("^[0-9A-F]{64}$");
    }

    [Fact]
    public async Task Unknown_emails_still_pay_for_a_password_check()
    {
        var service = CreateService();
        await service.RegisterAsync(Registration());
        _hasher.Verifications = 0;

        var unknown = () => service.LoginAsync(new LoginRequest { Email = "nobody@example.com", Password = "Passw0rdX" });

        (await unknown.Should().ThrowAsync<AuthenticationFailedException>()).Which.Code.Should().Be("invalid_credentials");
        _hasher.Verifications.Should().Be(1);
    }

    [Fact]
    public async Task Wrong_passwords_on_a_locked_account_get_the_generic_error_and_do_not_extend_the_lock()
    {
        _settings.Get<SecuritySettings>().MaxFailedLoginAttempts = 2;
        var service = CreateService();
        await service.RegisterAsync(Registration());
        var wrong = new LoginRequest { Email = "jane@example.com", Password = "wrong-password" };
        for (var i = 0; i < 2; i++)
            await FluentActions.Awaiting(() => service.LoginAsync(wrong)).Should().ThrowAsync<AuthenticationFailedException>();
        var lockoutEnd = _users.Documents.Single().LockoutEndUtc;
        lockoutEnd.Should().NotBeNull();

        _clock.Advance(TimeSpan.FromMinutes(1));
        var guess = () => service.LoginAsync(wrong);

        (await guess.Should().ThrowAsync<AuthenticationFailedException>()).Which.Code.Should().Be("invalid_credentials");
        _users.Documents.Single().LockoutEndUtc.Should().Be(lockoutEnd);
        _users.Documents.Single().FailedLoginAttempts.Should().Be(0);
    }

    [Fact]
    public async Task Parallel_failed_logins_are_all_counted()
    {
        _settings.Get<SecuritySettings>().MaxFailedLoginAttempts = 5;
        var service = CreateService();
        await service.RegisterAsync(Registration());
        var wrong = new LoginRequest { Email = "jane@example.com", Password = "wrong-password" };

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            FluentActions.Awaiting(() => Task.Run(() => service.LoginAsync(wrong))).Should().ThrowAsync<AuthenticationFailedException>()));

        _users.Documents.Single().LockoutEndUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task Logging_in_does_not_touch_existing_refresh_tokens()
    {
        var service = CreateService();
        var registered = await service.RegisterAsync(Registration());
        await service.RefreshAsync(new RefreshTokenRequest { RefreshToken = registered.RefreshToken });
        var before = _tokens.Documents.ToDictionary(t => t.Id, t => t.RevokedOnUtc);

        await service.LoginAsync(new LoginRequest { Email = "jane@example.com", Password = "Passw0rdX" });

        _tokens.Documents.Should().HaveCount(3);
        _tokens.Documents.Where(t => before.ContainsKey(t.Id)).Should().OnlyContain(t => t.RevokedOnUtc == before[t.Id]);
    }

    private sealed class CountingPasswordHasher : ECommerce.Application.Interfaces.Security.IPasswordHasher
    {
        private readonly BCryptPasswordHasher _inner = new();
        private int _verifications;

        public int Verifications
        {
            get => _verifications;
            set => _verifications = value;
        }

        public string Hash(string password) => _inner.Hash(password);

        public bool Verify(string password, string hash)
        {
            Interlocked.Increment(ref _verifications);
            return _inner.Verify(password, hash);
        }

        public bool NeedsRehash(string hash) => _inner.NeedsRehash(hash);
    }
}
