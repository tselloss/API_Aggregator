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
        var news = FakeSource("news", Create("Headline", source: "news"));
        var github = FakeSource("github");
        A.CallTo(() => github.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .ThrowsAsync(new HttpRequestException("Connection refused"));
        using var factory = CreateFactory(news, github);
        using var client = await CreateAuthorizedClientAsync(factory);

        var response = await client.GetAsync(new Uri("/api/aggregate?q=dotnet", UriKind.Relative), Ct);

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
        var news = FakeSource("news");
        using var factory = CreateFactory(news);
        using var client = await CreateAuthorizedClientAsync(factory);

        var response = await client.GetAsync(new Uri($"/api/aggregate?{query}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        A.CallTo(() => news.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    [Fact]
    public async Task Statistics_lists_every_source_with_three_buckets()
    {
        using var factory = CreateFactory(FakeSource("news"), FakeSource("github"));
        using var client = await CreateAuthorizedClientAsync(factory);

        var body = await client.GetFromJsonAsync<JsonElement>(new Uri("/api/statistics", UriKind.Relative), Ct);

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
        using var factory = CreateFactory(FakeSource("news"));
        using var client = factory.CreateClient();

        var anonymous = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");
        var forged = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
    }

    [Fact]
    public async Task Token_endpoint_rejects_wrong_credentials()
    {
        using var factory = CreateFactory(FakeSource("news"));
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            new Uri("/api/auth/token", UriKind.Relative), new { username = "demo", password = "wrong" }, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Health_answers_without_a_token()
    {
        using var factory = CreateFactory(FakeSource("news"));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("healthy", body.GetProperty("status").GetString());
        Assert.Equal("external-apis", Assert.Single(body.GetProperty("checks").EnumerateArray()).GetProperty("name").GetString());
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
