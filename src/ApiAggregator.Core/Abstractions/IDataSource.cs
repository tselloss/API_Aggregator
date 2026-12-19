using ApiAggregator.Core.Models;

namespace ApiAggregator.Core.Abstractions;

/// <summary>
/// An external API. Implementations should return data or throw; retries,
/// caching and fallback are added around them.
/// </summary>
public interface IDataSource
{
    string Name { get; }

    /// <summary>
    /// The category of every item this source returns, e.g. "news".
    /// </summary>
    string Category { get; }

    Task<SourceData> FetchAsync(FetchCriteria criteria, CancellationToken cancellationToken);
}
