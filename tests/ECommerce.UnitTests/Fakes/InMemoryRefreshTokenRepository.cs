using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Entities;

namespace ECommerce.UnitTests.Fakes;

public sealed class InMemoryRefreshTokenRepository : InMemoryRepository<RefreshToken>, IRefreshTokenRepository
{
    public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public Task<bool> TryRotateAsync(string tokenHash, string replacedByTokenHash, DateTime utcNow, CancellationToken cancellationToken = default) =>
        Task.FromResult(MutateByHash(tokenHash, token =>
        {
            if (!token.IsActive(utcNow))
                return false;
            token.RevokedOnUtc = utcNow;
            token.ReplacedByTokenHash = replacedByTokenHash;
            return true;
        }));

    public Task<bool> RevokeAsync(string tokenHash, DateTime utcNow, CancellationToken cancellationToken = default) =>
        Task.FromResult(MutateByHash(tokenHash, token =>
        {
            if (token.RevokedOnUtc is not null)
                return false;
            token.RevokedOnUtc = utcNow;
            return true;
        }));

    public Task RevokeFamilyAsync(string familyId, DateTime utcNow, CancellationToken cancellationToken = default)
    {
        foreach (var token in Documents.Where(t => t.FamilyId == familyId))
        {
            Mutate(token.Id, stored =>
            {
                if (stored.RevokedOnUtc is not null)
                    return false;
                stored.RevokedOnUtc = utcNow;
                return true;
            });
        }

        return Task.CompletedTask;
    }

    private bool MutateByHash(string tokenHash, Func<RefreshToken, bool> mutate)
    {
        var id = Documents.FirstOrDefault(t => t.TokenHash == tokenHash)?.Id;
        return id is not null && Mutate(id, mutate) is not null;
    }
}
