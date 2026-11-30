namespace ECommerce.Infrastructure.Caching;

public sealed class CacheOptions
{
    public const string SectionName = "Cache";

    public int DefaultCacheMinutes { get; set; } = 60;

    /// <summary>
    /// Upper bound on the number of cached entries. When reached, new entries are not cached
    /// until older ones expire or are compacted.
    /// </summary>
    public int MaxEntries { get; set; } = 10_000;
}
