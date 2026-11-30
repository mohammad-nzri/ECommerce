using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ECommerce.Domain.Entities;
using ECommerce.Domain.Enums;
using ECommerce.Infrastructure.Identity;
using ECommerce.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace ECommerce.UnitTests.Infrastructure;

public class JwtTokenServiceTests
{
    private readonly FakeTimeProvider _clock = new();

    private JwtTokenService CreateService(string? key = null) =>
        new(Options.Create(new JwtOptions { SigningKey = key ?? new string('s', 40), AccessTokenMinutes = 10 }), _clock);

    [Fact]
    public void Access_token_carries_identity_and_role()
    {
        var user = new User { Id = "u1", Email = "admin@example.com", FullName = "Ada", Role = UserRole.Admin };

        var token = CreateService().CreateAccessToken(user);

        token.ExpiresAtUtc.Should().Be(_clock.GetUtcNow().UtcDateTime.AddMinutes(10));
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token.Token);
        jwt.Subject.Should().Be("u1");
        jwt.Claims.Should().Contain(c => c.Value == "Admin" && (c.Type == "role" || c.Type == ClaimTypes.Role));
        jwt.Issuer.Should().Be("ECommerce");
    }

    [Fact]
    public void Refresh_tokens_are_random_and_hashed_deterministically()
    {
        var service = CreateService();

        var first = service.CreateRefreshToken();
        var second = service.CreateRefreshToken();

        first.Should().NotBe(second);
        service.HashRefreshToken(first).Should().Be(service.HashRefreshToken(first));
        service.HashRefreshToken(first).Should().NotBe(first);
    }

    [Fact]
    public void Short_signing_keys_are_rejected()
    {
        var act = () => JwtTokenService.CreateSigningKey("too-short");

        act.Should().Throw<InvalidOperationException>();
    }
}

public class BCryptPasswordHasherTests
{
    [Fact]
    public void Verifies_only_the_original_password()
    {
        var hasher = new BCryptPasswordHasher();
        var hash = hasher.Hash("Secret123");

        hash.Should().NotContain("Secret123");
        hasher.Verify("Secret123", hash).Should().BeTrue();
        hasher.Verify("secret123", hash).Should().BeFalse();
        hasher.Verify("Secret123", "not-a-hash").Should().BeFalse();
    }
}
