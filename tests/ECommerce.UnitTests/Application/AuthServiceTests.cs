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
    private readonly InMemoryRepository<User> _users = new();
    private readonly FakeSettingService _settings = new();
    private readonly FakeTimeProvider _clock = new();

    private AuthService CreateService()
    {
        var jwt = Options.Create(new JwtOptions { SigningKey = new string('k', 48) });
        return new AuthService(
            _users,
            new BCryptPasswordHasher(),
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
        _users.Documents.Single().RefreshTokens.Single().TokenHash.Should().NotBe(response.RefreshToken);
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
        var tokens = _users.Documents.Single().RefreshTokens;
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
        _users.Documents.Single().RefreshTokens.Should().OnlyContain(t => t.RevokedOnUtc != null);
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

        var stored = _users.Documents.Single().RefreshTokens.Single();
        stored.TokenHash.Should().NotContain(registered.RefreshToken);
        stored.TokenHash.Should().MatchRegex("^[0-9A-F]{64}$");
    }
}
