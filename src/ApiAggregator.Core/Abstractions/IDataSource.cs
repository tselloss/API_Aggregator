using ApiAggregator.Core.Models;

namespace ApiAggregator.Core.Abstractions;

/// <summary>
/// An external API. Implementations should return data or throw; retries,
/// caching and fallback are added around them.
/// </summary>
public interface IDataSource
{
    string Name { get; }

    Task<SourceData> FetchAsync(FetchCriteria criteria, CancellationToken cancellationToken);
}
