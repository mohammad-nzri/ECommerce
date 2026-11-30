using ECommerce.Infrastructure.Identity;

namespace ECommerce.UnitTests.Infrastructure;

public class PasswordHashingTests
{
    private readonly BCryptPasswordHasher _hasher = new();

    [Fact]
    public void Uses_bcrypt_with_at_least_twelve_rounds()
    {
        var hash = _hasher.Hash("Secret123");

        hash.Should().MatchRegex(@"^\$2[aby]\$\d{2}\$");
        int.Parse(hash.Substring(4, 2)).Should().BeGreaterThanOrEqualTo(12);
        _hasher.NeedsRehash(hash).Should().BeFalse();
    }

    [Fact]
    public void Same_password_gets_a_different_salt_each_time()
    {
        _hasher.Hash("Secret123").Should().NotBe(_hasher.Hash("Secret123"));
    }

    [Fact]
    public void Weaker_hashes_are_flagged_for_rehash()
    {
        var weak = BCrypt.Net.BCrypt.EnhancedHashPassword("Secret123", 10);

        _hasher.Verify("Secret123", weak).Should().BeTrue();
        _hasher.NeedsRehash(weak).Should().BeTrue();
    }
}
