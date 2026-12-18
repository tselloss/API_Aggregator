using ApiAggregator.Core.Models;

namespace ApiAggregator.Api.Contracts;

public sealed record AggregateResponse(
    IReadOnlyList<ItemResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    IReadOnlyList<SourceStatusResponse> Sources)
{
    public static AggregateResponse From(AggregationResult result) => new(
        result.Items.Select(ItemResponse.From).ToList(),
        result.Page,
        result.PageSize,
        result.TotalCount,
        (int)Math.Ceiling(result.TotalCount / (double)result.PageSize),
        result.Sources.Select(SourceStatusResponse.From).ToList());
}

public sealed record ItemResponse(
    string Source,
    string Category,
    string Title,
    string? Description,
    Uri? Url,
    DateTimeOffset Timestamp,
    double Relevance,
    IReadOnlyDictionary<string, string> Metadata)
{
    public static ItemResponse From(AggregatedItem item) => new(
        item.Source,
        item.Category,
        item.Title,
        item.Description,
        item.Url,
        item.Timestamp,
        Math.Round(item.Relevance, 3),
        item.Metadata);
}

public sealed record SourceStatusResponse(
    string Name,
    SourceStatus Status,
    int ItemCount,
    long DurationMs,
    bool FromCache,
    string? Error)
{
    public static SourceStatusResponse From(SourceResult result) => new(
        result.Source,
        result.Status,
        result.ItemCount,
        (long)result.Duration.TotalMilliseconds,
        result.FromCache,
        result.Error);
}
