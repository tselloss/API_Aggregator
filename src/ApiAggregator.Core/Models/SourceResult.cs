namespace ApiAggregator.Core.Models;

public enum SourceStatus
{
    Ok,

    /// <summary>
    /// The call failed and the last cached data was returned instead.
    /// </summary>
    Stale,

    Failed,
}

public sealed record SourceResult(
    string Source,
    SourceStatus Status,
    int ItemCount,
    TimeSpan Duration,
    bool FromCache,
    string? Error = null);
