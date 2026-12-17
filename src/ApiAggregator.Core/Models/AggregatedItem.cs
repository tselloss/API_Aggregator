using System.Collections.ObjectModel;

namespace ApiAggregator.Core.Models;

/// <summary>
/// Common shape that every source maps its data to.
/// </summary>
public sealed record AggregatedItem
{
    public required string Source { get; init; }

    public required string Category { get; init; }

    public required string Title { get; init; }

    public string? Description { get; init; }

    public Uri? Url { get; init; }

    public required DateTimeOffset Timestamp { get; init; }

    /// <summary>
    /// 0 to 1, higher is more relevant.
    /// </summary>
    public double Relevance { get; init; }

    public IReadOnlyDictionary<string, string> Metadata { get; init; } = ReadOnlyDictionary<string, string>.Empty;
}
