namespace ECommerce.Application.Interfaces.Security;

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);

    /// <summary>
    /// True when the hash was produced with weaker parameters than the current ones and should be
    /// replaced the next time the plain password is available.
    /// </summary>
    bool NeedsRehash(string passwordHash);
}
