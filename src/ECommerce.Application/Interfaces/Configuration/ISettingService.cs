using ECommerce.Domain.Common;

namespace ECommerce.Application.Interfaces.Configuration;

/// <summary>
/// Loads and saves strongly typed settings groups stored in the database.
/// </summary>
public interface ISettingService
{
    Task<T> LoadAsync<T>(CancellationToken cancellationToken = default) where T : class, ISettings, new();

    Task SaveAsync<T>(T settings, CancellationToken cancellationToken = default) where T : class, ISettings, new();
}
