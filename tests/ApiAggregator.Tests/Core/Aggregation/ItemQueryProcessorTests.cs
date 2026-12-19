using ApiAggregator.Core.Aggregation;
using ApiAggregator.Core.Models;
using static ApiAggregator.Tests.TestSupport.TestItems;

namespace ApiAggregator.Tests.Core.Aggregation;

public class ItemQueryProcessorTests
{
    private readonly ItemQueryProcessor _processor = new();

    [Fact]
    public void Apply_keeps_only_the_requested_category_ignoring_case()
    {
        // Arrange
        AggregatedItem[] items =
        [
            Create("Rain", category: "weather"),
            Create("Release notes", category: "news"),
            Create("Sunny", category: "Weather"),
        ];

        // Act
        var page = _processor.Apply(items, new AggregationQuery { Category = "WEATHER" });

        // Assert
        Assert.Equal(["Rain", "Sunny"], page.Items.Select(i => i.Title).Order());
        Assert.Equal(2, page.TotalCount);
    }

    [Fact]
    public void Apply_keeps_items_inside_the_date_range_including_both_ends()
    {
        // Arrange
        AggregatedItem[] items =
        [
            Create("Before", timestamp: BaseTime.AddDays(-2)),
            Create("Start", timestamp: BaseTime.AddDays(-1)),
            Create("Middle", timestamp: BaseTime),
            Create("End", timestamp: BaseTime.AddDays(1)),
            Create("After", timestamp: BaseTime.AddDays(2)),
        ];

        var query = new AggregationQuery
        {
            From = BaseTime.AddDays(-1),
            To = BaseTime.AddDays(1),
            SortDirection = SortDirection.Ascending,
        };

        // Act
        var page = _processor.Apply(items, query);

        // Assert
        Assert.Equal(["Start", "Middle", "End"], page.Items.Select(i => i.Title));
    }

    [Theory]
    [InlineData(SortDirection.Descending, new[] { "Newest", "Middle", "Oldest" })]
    [InlineData(SortDirection.Ascending, new[] { "Oldest", "Middle", "Newest" })]
    public void Apply_sorts_by_date(SortDirection direction, string[] expected)
    {
        // Arrange
        AggregatedItem[] items =
        [
            Create("Middle", timestamp: BaseTime),
            Create("Oldest", timestamp: BaseTime.AddHours(-1)),
            Create("Newest", timestamp: BaseTime.AddHours(1)),
        ];

        // Act
        var page = _processor.Apply(items, new AggregationQuery { SortBy = SortField.Date, SortDirection = direction });

        // Assert
        Assert.Equal(expected, page.Items.Select(i => i.Title));
    }

    [Theory]
    [InlineData(SortDirection.Descending, new[] { "High", "Medium", "Low" })]
    [InlineData(SortDirection.Ascending, new[] { "Low", "Medium", "High" })]
    public void Apply_sorts_by_relevance(SortDirection direction, string[] expected)
    {
        // Arrange
        AggregatedItem[] items =
        [
            Create("Medium", relevance: 5),
            Create("Low", relevance: 1),
            Create("High", relevance: 10),
        ];

        // Act
        var page = _processor.Apply(items, new AggregationQuery { SortBy = SortField.Relevance, SortDirection = direction });

        // Assert
        Assert.Equal(expected, page.Items.Select(i => i.Title));
    }

    [Fact]
    public void Apply_returns_the_requested_page_and_the_total_count()
    {
        // Arrange
        var items = Enumerable.Range(1, 25)
            .Select(i => Create($"Item {i:00}", timestamp: BaseTime.AddMinutes(i)))
            .ToList();

        var query = new AggregationQuery { SortDirection = SortDirection.Ascending, Page = 2, PageSize = 10 };

        // Act
        var page = _processor.Apply(items, query);

        // Assert
        Assert.Equal(25, page.TotalCount);
        Assert.Equal(10, page.Items.Count);
        Assert.Equal("Item 11", page.Items[0].Title);
        Assert.Equal("Item 20", page.Items[^1].Title);
    }
}
