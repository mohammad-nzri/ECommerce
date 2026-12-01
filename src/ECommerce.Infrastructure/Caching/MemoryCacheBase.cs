using System.Collections.Concurrent;
using ECommerce.Application.Interfaces.Caching;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure.Caching;

/// <summary>
/// In-process implementation of <see cref="ICacheBase"/>.
/// </summary>
/// <remarks>
/// Uses a private <see cref="MemoryCache"/> with a size limit (each entry counts as 1) rather than the
/// shared <see cref="IMemoryCache"/>, so other libraries are not forced to supply entry sizes.
/// Expiration is always absolute: an entry that is read constantly still expires on time.
/// <para>
/// Every invalidation bumps a generation counter. A value loaded by <see cref="GetAsync{T}"/> is only
/// stored when no invalidation happened while it was being loaded, so a slow read that started before
/// an update can never put the old value back after the update removed it.
/// </para>
/// </remarks>
public sealed class MemoryCacheBase : ICacheBase, IDisposable
{
    private readonly MemoryCache _cache;
    private readonly CacheOptions _options;
    private readonly ConcurrentDictionary<string, byte> _keys = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);
    private long _generation;

    public MemoryCacheBase(IOptions<CacheOptions> options)
    {
        _options = options.Value;
        _cache = new MemoryCache(new MemoryCacheOptions
        {
            SizeLimit = _options.MaxEntries > 0 ? _options.MaxEntries : null,
            CompactionPercentage = 0.2
        });
    }

    public int Count => _cache.Count;

    public bool TryGet<T>(string key, out T? value) => _cache.TryGetValue(key, out value);

    public async Task<T> GetAsync<T>(string key, Func<Task<T>> acquire, int? cacheMinutes = null)
    {
        if (_cache.TryGetValue(key, out T? cached))
            return cached!;

        // One caller loads a missing key; concurrent callers wait for it instead of hitting the database too.
        var gate = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            if (_cache.TryGetValue(key, out cached))
                return cached!;

            var generation = Interlocked.Read(ref _generation);
            var value = await acquire();
            if (Interlocked.Read(ref _generation) == generation)
                Store(key, value, cacheMinutes);
            return value;
        }
        finally
        {
            gate.Release();
            _locks.TryRemove(new KeyValuePair<string, SemaphoreSlim>(key, gate));
        }
    }

    public Task SetAsync<T>(string key, T value, int? cacheMinutes = null)
    {
        Store(key, value, cacheMinutes);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key)
    {
        Interlocked.Increment(ref _generation);
        _cache.Remove(key);
        _keys.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task RemoveByPrefixAsync(string prefix)
    {
        Interlocked.Increment(ref _generation);
        foreach (var key in _keys.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
        {
            _cache.Remove(key);
            _keys.TryRemove(key, out _);
        }

        return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
        Interlocked.Increment(ref _generation);
        _cache.Compact(1.0);
        _keys.Clear();
        return Task.CompletedTask;
    }

    public void Dispose() => _cache.Dispose();

    private void Store<T>(string key, T value, int? cacheMinutes)
    {
        var minutes = cacheMinutes ?? _options.DefaultCacheMinutes;
        if (minutes <= 0)
            return;

        var entryOptions = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(minutes),
            Size = 1
        };
        entryOptions.RegisterPostEvictionCallback(OnEvicted);

        _cache.Set(key, value, entryOptions);

        // A full cache silently refuses the entry; only track keys that were actually stored.
        if (_cache.TryGetValue(key, out _))
            _keys[key] = 0;
    }

    private void OnEvicted(object key, object? value, EvictionReason reason, object? state)
    {
        if (reason == EvictionReason.Replaced || key is not string name)
            return;

        if (!_cache.TryGetValue(name, out _))
            _keys.TryRemove(name, out _);
    }
}
