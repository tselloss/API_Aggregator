using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using FakeItEasy;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static ApiAggregator.Tests.TestSupport.TestItems;

namespace ApiAggregator.Tests.Api;

public class ApiEndpointsTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Aggregate_returns_the_items_and_reports_a_failed_source()
    {
        // Arrange
        var news = FakeSource("news", Create("Headline", source: "news"));
        var github = FakeSource("github");
        A.CallTo(() => github.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .ThrowsAsync(new HttpRequestException("Connection refused"));
        using var factory = CreateFactory(news, github);
        using var client = await CreateAuthorizedClientAsync(factory);

        // Act
        var response = await client.GetAsync(new Uri("/api/aggregate?q=dotnet", UriKind.Relative), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("Headline", Assert.Single(body.GetProperty("items").EnumerateArray()).GetProperty("title").GetString());

        var statuses = body.GetProperty("sources").EnumerateArray()
            .ToDictionary(s => s.GetProperty("name").GetString()!, s => s.GetProperty("status").GetString());
        Assert.Equal("ok", statuses["news"]);
        Assert.Equal("failed", statuses["github"]);

        A.CallTo(() => news.FetchAsync(new FetchCriteria("dotnet", null), A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Theory]
    [InlineData("sources=twitter")]
    [InlineData("pageSize=0")]
    [InlineData("sortBy=banana")]
    [InlineData("from=2026-12-20&to=2026-12-01")]
    public async Task Aggregate_rejects_an_invalid_query(string query)
    {
        // Arrange
        var news = FakeSource("news");
        using var factory = CreateFactory(news);
        using var client = await CreateAuthorizedClientAsync(factory);

        // Act
        var response = await client.GetAsync(new Uri($"/api/aggregate?{query}", UriKind.Relative), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        A.CallTo(() => news.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    [Fact]
    public async Task Statistics_lists_every_source_with_three_buckets()
    {
        // Arrange
        using var factory = CreateFactory(FakeSource("news"), FakeSource("github"));
        using var client = await CreateAuthorizedClientAsync(factory);

        // Act
        var body = await client.GetFromJsonAsync<JsonElement>(new Uri("/api/statistics", UriKind.Relative), Ct);

        // Assert
        var sources = body.GetProperty("sources").EnumerateArray().ToList();
        Assert.Equal(["github", "news"], sources.Select(s => s.GetProperty("source").GetString()));
        Assert.All(sources, s => Assert.Equal(
            ["fast", "average", "slow"],
            s.GetProperty("buckets").EnumerateArray().Select(b => b.GetProperty("name").GetString())));
    }

    [Theory]
    [InlineData("/api/aggregate")]
    [InlineData("/api/statistics")]
    public async Task Endpoints_reject_a_request_without_a_valid_token(string path)
    {
        // Arrange
        using var factory = CreateFactory(FakeSource("news"));
        using var client = factory.CreateClient();

        // Act
        var anonymous = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");
        var forged = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
    }

    [Fact]
    public async Task Token_endpoint_rejects_wrong_credentials()
    {
        // Arrange
        using var factory = CreateFactory(FakeSource("news"));
        using var client = factory.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync(
            new Uri("/api/auth/token", UriKind.Relative), new { username = "demo", password = "wrong" }, Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Health_answers_without_a_token()
    {
        // Arrange
        using var factory = CreateFactory(FakeSource("news"));
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync(new Uri("/health", UriKind.Relative), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("healthy", body.GetProperty("status").GetString());
        Assert.Equal("external-apis", Assert.Single(body.GetProperty("checks").EnumerateArray()).GetProperty("name").GetString());
    }

    // Swagger UI builds its lists from these and checks input against them;
    // integer enums made it reject "relevance"
    [Fact]
    public async Task OpenApi_document_lists_the_allowed_values()
    {
        // Arrange
        using var factory = CreateFactory(FakeSource("news"), FakeSource("github"));
        using var client = factory.CreateClient();

        // Act
        var document = await client.GetFromJsonAsync<JsonElement>(new Uri("/openapi/v1.json", UriKind.Relative), Ct);

        // Assert
        var schemas = document.GetProperty("components").GetProperty("schemas");
        Assert.Equal(["date", "relevance"], Values(schemas.GetProperty("SortField")));
        Assert.Equal(["desc", "asc"], Values(schemas.GetProperty("SortOrder")));

        var parameters = document.GetProperty("paths").GetProperty("/api/aggregate").GetProperty("get")
            .GetProperty("parameters").EnumerateArray()
            .ToDictionary(p => p.GetProperty("name").GetString()!, p => p.GetProperty("schema"));
        Assert.Equal(["github", "news"], Values(parameters["sources"].GetProperty("items")));
        Assert.Equal(["github-items", "news-items"], Values(parameters["category"]));

        static IEnumerable<string?> Values(JsonElement schema) =>
            schema.GetProperty("enum").EnumerateArray().Select(v => v.GetString());
    }

    [Theory]
    [InlineData("sources=news,github")]
    [InlineData("sources=news&sources=github")] // how Swagger UI sends a multi-select
    public async Task Aggregate_accepts_sources_as_a_list_or_repeated(string query)
    {
        // Arrange
        var news = FakeSource("news");
        var github = FakeSource("github");
        var weather = FakeSource("weather");
        using var factory = CreateFactory(news, github, weather);
        using var client = await CreateAuthorizedClientAsync(factory);

        // Act
        var response = await client.GetAsync(new Uri($"/api/aggregate?{query}", UriKind.Relative), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        A.CallTo(() => news.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => github.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => weather.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    // the factory runs in Development, so the demo user comes from appsettings.Development.json
    private static async Task<HttpClient> CreateAuthorizedClientAsync(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            new Uri("/api/auth/token", UriKind.Relative), new { username = "demo", password = "demo-password" }, Ct);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    private static WebApplicationFactory<Program> CreateFactory(params IDataSource[] sources) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDataSource>();
                foreach (var source in sources)
                {
                    services.AddSingleton(source);
                }
            }));

    private static IDataSource FakeSource(string name, params AggregatedItem[] items)
    {
        var source = A.Fake<IDataSource>();
        A.CallTo(() => source.Name).Returns(name);
        A.CallTo(() => source.Category).Returns($"{name}-items");
        A.CallTo(() => source.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .Returns(new SourceData(items));
        return source;
    }
}
