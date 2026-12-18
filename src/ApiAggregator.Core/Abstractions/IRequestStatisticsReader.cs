using ApiAggregator.Core.Models;

namespace ApiAggregator.Core.Abstractions;

public interface IRequestStatisticsReader
{
    IReadOnlyList<SourceStatistics> GetAll();

    /// <summary>
    /// Requests per source since the given time, e.g. the last 5 minutes.
    /// </summary>
    IReadOnlyList<WindowStatistics> GetSince(DateTimeOffset since);
}
