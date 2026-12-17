using ApiAggregator.Core.Models;

namespace ApiAggregator.Tests.TestSupport;

internal static class TestItems
{
    public static readonly DateTimeOffset BaseTime = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    public static AggregatedItem Create(
        string title,
        string source = "test",
        string category = "news",
        DateTimeOffset? timestamp = null,
        double relevance = 0) =>
        new()
        {
            Source = source,
            Category = category,
            Title = title,
            Timestamp = timestamp ?? BaseTime,
            Relevance = relevance,
        };
}
