using ECommerce.Application.Interfaces.Security;

namespace ECommerce.Infrastructure.Identity;

public sealed class BCryptPasswordHasher : IPasswordHasher
{
    /// <summary>
    /// 2^12 rounds: roughly 250 ms per hash on current server hardware.
    /// </summary>
    public const int WorkFactor = 12;

    public string Hash(string password) => BCrypt.Net.BCrypt.EnhancedHashPassword(password, WorkFactor);

    public bool Verify(string password, string passwordHash)
    {
        if (string.IsNullOrEmpty(passwordHash))
            return false;

        try
        {
            return BCrypt.Net.BCrypt.EnhancedVerify(password, passwordHash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }

    public bool NeedsRehash(string passwordHash)
    {
        try
        {
            return BCrypt.Net.BCrypt.PasswordNeedsRehash(passwordHash, WorkFactor);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return true;
        }
    }
}
