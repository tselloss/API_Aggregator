using System.ComponentModel;
using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.Caching;

/// <summary>
/// Wraps a source with a cache. HybridCache also makes sure that concurrent requests for the
/// same data share one api call. When the api fails, the last good response is returned as stale.
/// </summary>
internal sealed partial class CachedDataSource : IDataSource
{
    private readonly IDataSource _inner;
    private readonly HybridCache _cache;
    private readonly IMemoryCache _lastGood;
    private readonly CachingOptions _options;
    private readonly ILogger<CachedDataSource> _logger;

    public CachedDataSource(
        IDataSource inner,
        HybridCache cache,
        IMemoryCache lastGood,
        IOptions<CachingOptions> options,
        ILogger<CachedDataSource> logger)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _lastGood = lastGood ?? throw new ArgumentNullException(nameof(lastGood));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public string Name => _inner.Name;

    public string Category => _inner.Category;

    public async Task<SourceData> FetchAsync(FetchCriteria criteria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        var key = CacheKey(Name, criteria);
        var fetchedNow = false;

        try
        {
            var entry = await _cache.GetOrCreateAsync(
                key,
                async token =>
                {
                    fetchedNow = true;
                    var data = await _inner.FetchAsync(criteria, token);
                    var items = new CachedItems(data.Items);

                    _lastGood.Set(LastGoodKey(key), items, _options.KeepLastGoodFor);
                    return items;
                },
                new HybridCacheEntryOptions { Expiration = _options.FreshFor, LocalCacheExpiration = _options.FreshFor },
                cancellationToken: cancellationToken);

            return new SourceData(entry.Items, fetchedNow ? DataFreshness.Live : DataFreshness.Cached);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested
            && _lastGood.TryGetValue(LastGoodKey(key), out CachedItems? stale)
            && stale is not null)
        {
            LogServingStale(exception, Name);
            return new SourceData(stale.Items, DataFreshness.Stale);
        }
    }

    // escaped so that e.g. keyword "a:b" and keyword "a" + city "b" can't end up with the same key
    internal static string CacheKey(string source, FetchCriteria criteria) =>
        $"source:{source}:{Normalize(criteria.Keyword)}:{Normalize(criteria.City)}";

    private static string LastGoodKey(string key) => $"last-good:{key}";

    private static string Normalize(string? value) =>
        Uri.EscapeDataString(value?.Trim().ToLowerInvariant() ?? "");

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Source} failed, returning the last good data instead")]
    private partial void LogServingStale(Exception exception, string source);

    // marked immutable so HybridCache can hand out the same instance instead of copying it
    [ImmutableObject(true)]
    internal sealed record CachedItems(IReadOnlyList<AggregatedItem> Items);
}
