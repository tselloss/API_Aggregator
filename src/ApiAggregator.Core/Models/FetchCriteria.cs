namespace ApiAggregator.Core.Models;

/// <summary>
/// What we ask the external APIs for. Filtering, sorting and paging are applied
/// afterwards, so the same fetched data can be cached and reused for all of them.
/// </summary>
public sealed record FetchCriteria(string? Keyword = null, string? City = null);
