using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;

namespace ApiAggregator.Core.Aggregation;

public sealed class ItemQueryProcessor : IItemQueryProcessor
{
    public ItemPage Apply(IEnumerable<AggregatedItem> items, AggregationQuery query)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.Page, 1, nameof(query.Page));
        ArgumentOutOfRangeException.ThrowIfLessThan(query.PageSize, 1, nameof(query.PageSize));

        var matching = Filter(items, query).ToList();

        // long, so a huge page number can't overflow
        var skip = (long)(query.Page - 1) * query.PageSize;
        if (skip >= matching.Count)
        {
            return new ItemPage([], matching.Count);
        }

        var page = Sort(matching, query)
            .Skip((int)skip)
            .Take(query.PageSize)
            .ToList();

        return new ItemPage(page, matching.Count);
    }

    private static IEnumerable<AggregatedItem> Filter(IEnumerable<AggregatedItem> items, AggregationQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            items = items.Where(item => string.Equals(item.Category, query.Category, StringComparison.OrdinalIgnoreCase));
        }

        if (query.From is { } from)
        {
            items = items.Where(item => item.Timestamp >= from);
        }

        if (query.To is { } to)
        {
            items = items.Where(item => item.Timestamp <= to);
        }

        return items;
    }

    private static IOrderedEnumerable<AggregatedItem> Sort(IEnumerable<AggregatedItem> items, AggregationQuery query)
    {
        var descending = query.SortDirection == SortDirection.Descending;

        var sorted = query.SortBy switch
        {
            SortField.Date => (descending
                    ? items.OrderByDescending(item => item.Timestamp)
                    : items.OrderBy(item => item.Timestamp))
                .ThenByDescending(item => item.Relevance),

            SortField.Relevance => (descending
                    ? items.OrderByDescending(item => item.Relevance)
                    : items.OrderBy(item => item.Relevance))
                .ThenByDescending(item => item.Timestamp),

            _ => throw new ArgumentOutOfRangeException(nameof(query), query.SortBy, "Unsupported sort field."),
        };

        // tie-breakers keep the order (and the pages) stable between requests
        return sorted
            .ThenBy(item => item.Source, StringComparer.Ordinal)
            .ThenBy(item => item.Title, StringComparer.Ordinal);
    }
}
