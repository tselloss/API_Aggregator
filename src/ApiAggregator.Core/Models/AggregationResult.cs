namespace ApiAggregator.Core.Models;

public sealed record AggregationResult(
    IReadOnlyList<AggregatedItem> Items,
    int TotalCount,
    int Page,
    int PageSize,
    IReadOnlyList<SourceResult> Sources);

public sealed record ItemPage(IReadOnlyList<AggregatedItem> Items, int TotalCount);
