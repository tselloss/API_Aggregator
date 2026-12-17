namespace ApiAggregator.Core.Models;

public enum SortField
{
    Date,
    Relevance,
}

public enum SortDirection
{
    Ascending,
    Descending,
}

public sealed record AggregationQuery
{
    public FetchCriteria Criteria { get; init; } = new();

    /// <summary>
    /// Empty means all sources.
    /// </summary>
    public IReadOnlyCollection<string> Sources { get; init; } = [];

    public string? Category { get; init; }

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }

    public SortField SortBy { get; init; } = SortField.Date;

    public SortDirection SortDirection { get; init; } = SortDirection.Descending;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
