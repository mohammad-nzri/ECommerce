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
