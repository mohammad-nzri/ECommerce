using ECommerce.Application.Interfaces.Caching;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Application.Interfaces.Security;
using ECommerce.Domain.Security;

namespace ECommerce.Application.Services;

public sealed class PermissionService : IPermissionService
{
    private readonly IRepository<PermissionRecord> _permissions;
    private readonly ICurrentUser _currentUser;
    private readonly ICacheBase _cache;

    public PermissionService(IRepository<PermissionRecord> permissions, ICurrentUser currentUser, ICacheBase cache)
    {
        _permissions = permissions;
        _currentUser = currentUser;
        _cache = cache;
    }

    public Task<bool> AuthorizeAsync(string permissionSystemName, CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Role is null)
            return Task.FromResult(false);

        return AuthorizeAsync(permissionSystemName, _currentUser.Role.Value.ToString(), cancellationToken);
    }

    public async Task<bool> AuthorizeAsync(string permissionSystemName, string role, CancellationToken cancellationToken = default)
    {
        var all = await GetAllAsync(cancellationToken);
        var permission = all.FirstOrDefault(p => p.SystemName == permissionSystemName);

        return permission is not null && permission.AllowedRoles.Contains(role, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<PermissionRecord>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _cache.GetAsync<IReadOnlyList<PermissionRecord>>(
            CacheKeys.PermissionsAll,
            async () => await _permissions.GetAllAsync(cancellationToken));
    }
}
