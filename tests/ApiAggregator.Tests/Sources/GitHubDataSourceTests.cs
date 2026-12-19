using System.Net;
using ApiAggregator.Core.Models;
using ApiAggregator.Sources.GitHub;
using ApiAggregator.Tests.TestSupport;

namespace ApiAggregator.Tests.Sources;

public class GitHubDataSourceTests
{
    private const string TwoRepositories = """
        {
          "total_count": 2,
          "items": [
            {
              "full_name": "dotnet/runtime",
              "html_url": "https://github.com/dotnet/runtime",
              "description": ".NET runtime",
              "stargazers_count": 15000,
              "forks_count": 4700,
              "language": "C#",
              "created_at": "2019-09-24T23:36:39Z",
              "pushed_at": "2026-12-17T08:00:00Z"
            },
            {
              "full_name": "someone/tool",
              "html_url": "https://github.com/someone/tool",
              "description": null,
              "stargazers_count": 10,
              "forks_count": 0,
              "language": null,
              "created_at": "2025-01-01T00:00:00Z",
              "pushed_at": null
            }
          ]
        }
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FetchAsync_maps_repositories_to_items()
    {
        // Arrange
        var network = new StubHttpMessageHandler().Respond("search/repositories", TwoRepositories);
        var source = SourceTestHost.Create(s => s.AddGitHubSource(), network);

        // Act
        var data = await source.FetchAsync(new FetchCriteria("dotnet"), Ct);

        // Assert
        Assert.Equal("github", source.Name);
        Assert.Equal(DataFreshness.Live, data.Freshness);
        Assert.Equal(2, data.Items.Count);

        var first = data.Items[0];
        Assert.Equal("github", first.Source);
        Assert.Equal("repositories", first.Category);
        Assert.Equal("dotnet/runtime", first.Title);
        Assert.Equal(".NET runtime", first.Description);
        Assert.Equal(new Uri("https://github.com/dotnet/runtime"), first.Url);
        Assert.Equal(DateTimeOffset.Parse("2026-12-17T08:00:00Z", System.Globalization.CultureInfo.InvariantCulture), first.Timestamp);
        Assert.Equal("15000", first.Metadata["stars"]);
        Assert.Equal("C#", first.Metadata["language"]);
    }

    [Fact]
    public async Task FetchAsync_searches_for_the_keyword()
    {
        // Arrange
        var network = new StubHttpMessageHandler().Respond("search/repositories", TwoRepositories);
        var source = SourceTestHost.Create(s => s.AddGitHubSource(), network);

        // Act
        await source.FetchAsync(new FetchCriteria("  web api  "), Ct);

        // Assert
        var request = Assert.Single(network.Requests);
        Assert.Equal("https://api.github.com/search/repositories", request.RequestUri.GetLeftPart(UriPartial.Path));
        Assert.Contains("q=web api&", request.Query);
        Assert.Contains("per_page=20", request.Query);
        Assert.DoesNotContain("sort=", request.Query);
    }

    [Fact]
    public async Task FetchAsync_sends_the_headers_github_requires()
    {
        // Arrange
        var network = new StubHttpMessageHandler().Respond("search/repositories", TwoRepositories);
        var source = SourceTestHost.Create(s => s.AddGitHubSource(), network);

        // Act
        await source.FetchAsync(new FetchCriteria("dotnet"), Ct);

        // Assert
        var headers = Assert.Single(network.Requests).Headers;
        Assert.Equal("ApiAggregator", headers["User-Agent"]);
        Assert.Equal("application/vnd.github+json", headers["Accept"]);
        Assert.Equal("2022-11-28", headers["X-GitHub-Api-Version"]);
        Assert.False(headers.ContainsKey("Authorization"));
    }

    [Fact]
    public async Task FetchAsync_throws_when_github_returns_an_error()
    {
        // Arrange
        // rate limit exceeded
        var network = new StubHttpMessageHandler()
            .Respond("search/repositories", """{ "message": "API rate limit exceeded" }""", HttpStatusCode.Forbidden);
        var source = SourceTestHost.Create(s => s.AddGitHubSource(), network);

        // Act & Assert
        await Assert.ThrowsAsync<HttpRequestException>(() => source.FetchAsync(new FetchCriteria("dotnet"), Ct));
    }
}
