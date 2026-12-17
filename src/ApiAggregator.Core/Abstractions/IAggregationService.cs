using ApiAggregator.Core.Models;

namespace ApiAggregator.Core.Abstractions;

public interface IAggregationService
{
    IReadOnlyList<string> SourceNames { get; }

    Task<AggregationResult> AggregateAsync(AggregationQuery query, CancellationToken cancellationToken);
}
