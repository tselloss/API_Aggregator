using ApiAggregator.Core.Models;
using ApiAggregator.Sources.NewsApi;
using ApiAggregator.Tests.TestSupport;

namespace ApiAggregator.Tests.Sources;

public class NewsApiDataSourceTests
{
    private const string ThreeArticles = """
        {
          "status": "ok",
          "totalResults": 3,
          "articles": [
            {
              "source": { "id": "the-verge", "name": "The Verge" },
              "author": "Jane Doe",
              "title": ".NET 10 is out",
              "description": "What's new in the release.",
              "url": "https://example.com/dotnet-10",
              "urlToImage": "https://example.com/dotnet-10.png",
              "publishedAt": "2026-12-16T09:30:00Z",
              "content": "..."
            },
            {
              "source": { "id": null, "name": "[Removed]" },
              "author": null,
              "title": "[Removed]",
              "description": "[Removed]",
              "url": "https://removed.com",
              "urlToImage": null,
              "publishedAt": "2026-12-15T00:00:00Z",
              "content": "[Removed]"
            },
            {
              "source": { "id": null, "name": "Some Blog" },
              "author": null,
              "title": "Async tips",
              "description": null,
              "url": "https://example.com/async",
              "urlToImage": null,
              "publishedAt": "2026-12-14T07:00:00Z",
              "content": null
            }
          ]
        }
        """;

    private static readonly Dictionary<string, string?> WithKey = new()
    {
        ["Sources:NewsApi:ApiKey"] = "test-key",
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FetchAsync_maps_articles_to_items()
    {
        // Arrange
        var network = new StubHttpMessageHandler().Respond("newsapi.org", ThreeArticles);
        var source = SourceTestHost.Create(s => s.AddNewsApiSource(), network, WithKey);

        // Act
        var data = await source.FetchAsync(new FetchCriteria("dotnet"), Ct);

        // Assert
        Assert.Equal("newsapi", source.Name);

        var first = data.Items[0];
        Assert.Equal("newsapi", first.Source);
        Assert.Equal("news", first.Category);
        Assert.Equal(".NET 10 is out", first.Title);
        Assert.Equal("What's new in the release.", first.Description);
        Assert.Equal(new Uri("https://example.com/dotnet-10"), first.Url);
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 9, 30, 0, TimeSpan.Zero), first.Timestamp);
        Assert.Equal("The Verge", first.Metadata["publisher"]);
        Assert.Equal("Jane Doe", first.Metadata["author"]);
    }

    [Fact]
    public async Task FetchAsync_skips_removed_articles_and_ranks_the_rest()
    {
        // Arrange
        var network = new StubHttpMessageHandler().Respond("newsapi.org", ThreeArticles);
        var source = SourceTestHost.Create(s => s.AddNewsApiSource(), network, WithKey);

        // Act
        var data = await source.FetchAsync(new FetchCriteria("dotnet"), Ct);

        // Assert
        Assert.Equal([".NET 10 is out", "Async tips"], data.Items.Select(i => i.Title));
        Assert.Equal([1.0, 0.5], data.Items.Select(i => i.Relevance));
        Assert.Null(data.Items[1].Description);
    }

    [Fact]
    public async Task FetchAsync_sends_the_key_as_a_header_not_in_the_url()
    {
        // Arrange
        var network = new StubHttpMessageHandler().Respond("newsapi.org", ThreeArticles);
        var source = SourceTestHost.Create(s => s.AddNewsApiSource(), network, WithKey);

        // Act
        await source.FetchAsync(new FetchCriteria("dotnet"), Ct);

        // Assert
        var request = Assert.Single(network.Requests);
        Assert.Equal("test-key", request.Headers["X-Api-Key"]);
        Assert.Equal("ApiAggregator", request.Headers["User-Agent"]);
        Assert.DoesNotContain("test-key", request.RequestUri.ToString());
    }

    [Fact]
    public async Task FetchAsync_throws_without_calling_the_api_when_there_is_no_key()
    {
        // Arrange
        var network = new StubHttpMessageHandler().Respond("newsapi.org", ThreeArticles);
        var source = SourceTestHost.Create(s => s.AddNewsApiSource(), network);

        // Act
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => source.FetchAsync(new FetchCriteria("dotnet"), Ct));

        // Assert
        Assert.Contains("ApiKey", error.Message);
        Assert.Empty(network.Requests);
    }
}
