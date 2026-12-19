using System.Net;
using System.Net.Http.Json;
using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.DependencyInjection;
using ApiAggregator.Core.Models;
using ApiAggregator.Infrastructure.DependencyInjection;
using ApiAggregator.Tests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApiAggregator.Tests.Infrastructure;

public sealed class AggregatedSourceWiringTests : IDisposable
{
    private readonly List<ServiceProvider> _providers = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _providers.ForEach(p => p.Dispose());

    [Fact]
    public void The_aggregator_sees_the_source_through_the_cache()
    {
        // Arrange
        var provider = BuildProvider(_ => Ok());

        // Act
        var source = Assert.Single(provider.GetServices<IDataSource>());

        // Assert
        Assert.Equal("echo", source.Name);
        Assert.Equal("CachedDataSource", source.GetType().Name);
    }

    [Fact]
    public async Task A_temporary_failure_is_retried_and_every_attempt_is_counted()
    {
        // Arrange
        var attempts = 0;
        var provider = BuildProvider(_ => ++attempts == 1 ? Status(HttpStatusCode.ServiceUnavailable) : Ok());
        var source = provider.GetServices<IDataSource>().Single();

        // Act
        var data = await source.FetchAsync(new FetchCriteria("x"), Ct);

        // Assert
        Assert.Equal(DataFreshness.Live, data.Freshness);
        Assert.Equal(2, attempts);

        var stats = Assert.Single(provider.GetRequiredService<IRequestStatisticsReader>().GetAll());
        Assert.Equal("echo", stats.Source);
        Assert.Equal(2, stats.TotalRequests);
        Assert.Equal(1, stats.FailedRequests);
    }

    [Fact]
    public async Task Cached_responses_do_not_call_the_api_or_count_as_requests()
    {
        // Arrange
        var attempts = 0;
        var provider = BuildProvider(_ => { attempts++; return Ok(); });

        // Act
        await provider.GetServices<IDataSource>().Single().FetchAsync(new FetchCriteria("x"), Ct);
        var second = await provider.GetServices<IDataSource>().Single().FetchAsync(new FetchCriteria("x"), Ct);

        // Assert
        Assert.Equal(DataFreshness.Cached, second.Freshness);
        Assert.Equal(1, attempts);
        Assert.Equal(1, provider.GetRequiredService<IRequestStatisticsReader>().GetAll().Single().TotalRequests);
    }

    private ServiceProvider BuildProvider(Func<HttpRequestMessage, HttpResponseMessage> network)
    {
        var configuration = new Dictionary<string, string?> { ["Resilience:RetryDelay"] = "00:00:00" };

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(configuration).Build());
        services.AddLogging();
        services.AddAggregatorInfrastructure();

        services.AddDataSourceClient<EchoSource>("echo", (_, client) => client.BaseAddress = new Uri("https://echo.test/"))
            .ConfigurePrimaryHttpMessageHandler(() => new LambdaHttpMessageHandler(request => Task.FromResult(network(request))))
            .AsAggregatedSource();

        var provider = services.BuildServiceProvider(validateScopes: true);
        _providers.Add(provider);
        return provider;
    }

    private static HttpResponseMessage Ok() => new(HttpStatusCode.OK) { Content = JsonContent.Create(new[] { "one" }) };

    private static HttpResponseMessage Status(HttpStatusCode status) => new(status);

    private sealed class EchoSource(HttpClient httpClient) : IDataSource
    {
        public string Name => "echo";

        public string Category => "test";

        public async Task<SourceData> FetchAsync(FetchCriteria criteria, CancellationToken cancellationToken)
        {
            var titles = await httpClient.GetFromJsonAsync<string[]>("items", cancellationToken) ?? [];
            return new SourceData(titles.Select(title => TestItems.Create(title, source: Name)).ToList());
        }
    }
}
