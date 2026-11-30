namespace ECommerce.Application.Interfaces.Caching;

/// <summary>
/// Application cache. Entries always expire at a fixed time after they are created and the
/// number of entries is bounded, so the cache cannot grow with traffic.
/// </summary>
public interface ICacheBase
{
    bool TryGet<T>(string key, out T? value);

    Task<T> GetAsync<T>(string key, Func<Task<T>> acquire, int? cacheMinutes = null);

    Task SetAsync<T>(string key, T value, int? cacheMinutes = null);

    Task RemoveAsync(string key);

    Task RemoveByPrefixAsync(string prefix);

    Task ClearAsync();
}
