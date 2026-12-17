namespace ApiAggregator.Core.Models;

public enum DataFreshness
{
    Live,
    Cached,
    Stale,
}

public sealed record SourceData(IReadOnlyList<AggregatedItem> Items, DataFreshness Freshness = DataFreshness.Live);
