using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using ApiAggregator.Infrastructure.Caching;
using FakeItEasy;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static ApiAggregator.Tests.TestSupport.TestItems;

namespace ApiAggregator.Tests.Infrastructure;

public sealed class CachedDataSourceTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly HybridCache _cache;
    private readonly IDataSource _inner = A.Fake<IDataSource>();
    private readonly CachedDataSource _source;

    public CachedDataSourceTests()
    {
        _provider = new ServiceCollection().AddHybridCache().Services.BuildServiceProvider();
        _cache = _provider.GetRequiredService<HybridCache>();

        A.CallTo(() => _inner.Name).Returns("github");
        A.CallTo(() => _inner.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .Returns(new SourceData([Create("Repo")]));

        _source = new CachedDataSource(
            _inner,
            _cache,
            _provider.GetRequiredService<IMemoryCache>(),
            Options.Create(new CachingOptions()),
            NullLogger<CachedDataSource>.Instance);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _provider.Dispose();

    [Fact]
    public async Task First_call_goes_to_the_api_and_the_next_one_is_served_from_cache()
    {
        // Act
        var first = await _source.FetchAsync(new FetchCriteria("dotnet"), Ct);
        var second = await _source.FetchAsync(new FetchCriteria("dotnet"), Ct);

        // Assert
        Assert.Equal(DataFreshness.Live, first.Freshness);
        Assert.Equal(DataFreshness.Cached, second.Freshness);
        Assert.Equal("Repo", Assert.Single(second.Items).Title);
        A.CallTo(() => _inner.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task Falls_back_to_the_last_good_data_when_the_api_fails()
    {
        // Arrange
        var criteria = new FetchCriteria("dotnet");
        await _source.FetchAsync(criteria, Ct);
        await ExpireFreshEntry(criteria);
        A.CallTo(() => _inner.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var data = await _source.FetchAsync(criteria, Ct);

        // Assert
        Assert.Equal(DataFreshness.Stale, data.Freshness);
        Assert.Equal("Repo", Assert.Single(data.Items).Title);
    }

    [Fact]
    public async Task Rethrows_when_the_api_fails_and_there_is_nothing_to_fall_back_to()
    {
        // Arrange
        A.CallTo(() => _inner.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act & Assert
        await Assert.ThrowsAsync<HttpRequestException>(() => _source.FetchAsync(new FetchCriteria("dotnet"), Ct));
    }

    [Fact]
    public async Task Concurrent_requests_for_the_same_data_share_one_api_call()
    {
        // Arrange
        var release = new TaskCompletionSource<SourceData>(TaskCreationOptions.RunContinuationsAsynchronously);
        A.CallTo(() => _inner.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._)).Returns(release.Task);

        // Act
        var calls = Enumerable.Range(0, 5).Select(_ => _source.FetchAsync(new FetchCriteria("dotnet"), Ct)).ToList();
        release.SetResult(new SourceData([Create("Repo")]));
        var results = await Task.WhenAll(calls);

        // Assert
        A.CallTo(() => _inner.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        Assert.Single(results, r => r.Freshness == DataFreshness.Live);
        Assert.All(results, r => Assert.Single(r.Items));
    }

    private async Task ExpireFreshEntry(FetchCriteria criteria) =>
        await _cache.RemoveAsync(CachedDataSource.CacheKey("github", criteria), Ct);
}
