using System.Text.Json;
using ECommerce.Application.Interfaces.Caching;
using ECommerce.Application.Interfaces.Configuration;
using ECommerce.Application.Interfaces.Persistence;
using ECommerce.Domain.Common;
using ECommerce.Domain.Entities;

namespace ECommerce.Application.Services;

public sealed class SettingService : ISettingService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IRepository<Setting> _settings;
    private readonly ICacheBase _cache;
    private readonly TimeProvider _clock;

    public SettingService(IRepository<Setting> settings, ICacheBase cache, TimeProvider clock)
    {
        _settings = settings;
        _cache = cache;
        _clock = clock;
    }

    public async Task<T> LoadAsync<T>(CancellationToken cancellationToken = default) where T : class, ISettings, new()
    {
        var name = typeof(T).Name;

        // The cache holds the raw JSON so every caller gets its own instance and can't mutate a shared one.
        var json = await _cache.GetAsync(CacheKeys.ForSetting(name), async () =>
        {
            var setting = await _settings.FirstOrDefaultAsync(s => s.Name == name, cancellationToken);
            return setting?.Value ?? string.Empty;
        });

        return string.IsNullOrEmpty(json)
            ? new T()
            : JsonSerializer.Deserialize<T>(json, JsonOptions) ?? new T();
    }

    public async Task SaveAsync<T>(T settings, CancellationToken cancellationToken = default) where T : class, ISettings, new()
    {
        ArgumentNullException.ThrowIfNull(settings);

        var name = typeof(T).Name;
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        var now = _clock.GetUtcNow().UtcDateTime;

        var existing = await _settings.FirstOrDefaultAsync(s => s.Name == name, cancellationToken);
        if (existing is null)
        {
            await _settings.InsertAsync(new Setting { Name = name, Value = json, CreatedOnUtc = now }, cancellationToken);
        }
        else
        {
            existing.Value = json;
            existing.UpdatedOnUtc = now;
            await _settings.UpdateAsync(existing, cancellationToken);
        }

        await _cache.RemoveAsync(CacheKeys.ForSetting(name));
    }
}
