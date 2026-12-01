using System.Security.Cryptography;

namespace ECommerce.Infrastructure.Identity;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "ECommerce";

    public string Audience { get; set; } = "ECommerce.Clients";

    /// <summary>
    /// HMAC-SHA256 key. Must be at least 32 characters; supply it through user secrets or an environment variable.
    /// In the Development environment an empty key is replaced by <see cref="EphemeralDevelopmentKey"/>.
    /// </summary>
    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>
    /// Random key created once per process, used in Development when no key is configured.
    /// </summary>
    internal static string EphemeralDevelopmentKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
}
