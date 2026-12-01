using ECommerce.Infrastructure.Caching;
using Microsoft.Extensions.Options;

namespace ECommerce.UnitTests.Infrastructure;

public sealed class MemoryCacheBaseTests : IDisposable
{
    private readonly MemoryCacheBase _cache = new(Options.Create(new CacheOptions { MaxEntries = 3 }));

    [Fact]
    public async Task Acquires_once_and_serves_from_cache()
    {
        var calls = 0;
        Task<int> Acquire() => Task.FromResult(++calls);

        (await _cache.GetAsync("a", Acquire)).Should().Be(1);
        (await _cache.GetAsync("a", Acquire)).Should().Be(1);
        calls.Should().Be(1);
    }

    [Fact]
    public async Task Concurrent_misses_acquire_once()
    {
        var calls = 0;
        async Task<int> Acquire()
        {
            Interlocked.Increment(ref calls);
            await Task.Delay(50);
            return 42;
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => _cache.GetAsync("slow", Acquire)));

        results.Should().OnlyContain(r => r == 42);
        calls.Should().Be(1);
    }

    [Fact]
    public async Task A_value_loaded_before_an_invalidation_is_not_cached()
    {
        var release = new TaskCompletionSource();
        var loads = 0;
        async Task<string> SlowStaleLoad()
        {
            Interlocked.Increment(ref loads);
            await release.Task;
            return "old price";
        }

        var slow = _cache.GetAsync("product:1", SlowStaleLoad);
        await _cache.RemoveAsync("product:1"); // the product was updated while the slow read was running
        release.SetResult();
        (await slow).Should().Be("old price");

        var next = await _cache.GetAsync("product:1", () => Task.FromResult("new price"));

        next.Should().Be("new price", "a load that started before the invalidation must not overwrite it");
    }

    [Fact]
    public async Task A_prefix_invalidation_during_a_load_also_discards_it()
    {
        var release = new TaskCompletionSource();
        var slow = _cache.GetAsync("settings:store", async () =>
        {
            await release.Task;
            return 1;
        });
        await _cache.RemoveByPrefixAsync("settings:");
        release.SetResult();
        await slow;

        (await _cache.GetAsync("settings:store", () => Task.FromResult(2))).Should().Be(2);
    }

    [Fact]
    public async Task RemoveByPrefix_only_removes_matching_keys()
    {
        await _cache.SetAsync("catalog.product.1", 1);
        await _cache.SetAsync("catalog.product.2", 2);
        await _cache.SetAsync("catalog.category.1", 3);

        await _cache.RemoveByPrefixAsync("catalog.product.");

        _cache.TryGet<int>("catalog.product.1", out _).Should().BeFalse();
        _cache.TryGet<int>("catalog.product.2", out _).Should().BeFalse();
        _cache.TryGet<int>("catalog.category.1", out var category).Should().BeTrue();
        category.Should().Be(3);
    }

    [Fact]
    public async Task Never_holds_more_than_the_configured_number_of_entries()
    {
        for (var i = 0; i < 10; i++)
            await _cache.SetAsync($"key.{i}", i);

        _cache.Count.Should().BeLessThanOrEqualTo(3);
    }

    [Fact]
    public async Task Zero_minutes_bypasses_the_cache()
    {
        var calls = 0;
        Task<int> Acquire() => Task.FromResult(++calls);

        await _cache.GetAsync("nocache", Acquire, cacheMinutes: 0);
        await _cache.GetAsync("nocache", Acquire, cacheMinutes: 0);

        calls.Should().Be(2);
    }

    public void Dispose() => _cache.Dispose();
}
