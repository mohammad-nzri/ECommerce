using ECommerce.Domain.Security;

namespace ECommerce.Application.Interfaces.Security;

public interface IPermissionService
{
    Task<bool> AuthorizeAsync(string permissionSystemName, CancellationToken cancellationToken = default);

    Task<bool> AuthorizeAsync(string permissionSystemName, string role, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PermissionRecord>> GetAllAsync(CancellationToken cancellationToken = default);
}
