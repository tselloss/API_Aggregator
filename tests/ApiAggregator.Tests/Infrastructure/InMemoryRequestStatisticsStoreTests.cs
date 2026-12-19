using ApiAggregator.Infrastructure.Statistics;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace ApiAggregator.Tests.Infrastructure;

public class InMemoryRequestStatisticsStoreTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(0, "fast")]
    [InlineData(99.9, "fast")]
    [InlineData(100, "average")]
    [InlineData(200, "average")]
    [InlineData(200.1, "slow")]
    [InlineData(5000, "slow")]
    public void Record_puts_the_request_in_the_right_bucket(double milliseconds, string expectedBucket)
    {
        // Arrange
        var store = CreateStore();

        // Act
        store.Record("github", TimeSpan.FromMilliseconds(milliseconds), succeeded: true);

        // Assert
        var buckets = Assert.Single(store.GetAll()).Buckets;
        Assert.Equal(1, buckets.Single(b => b.Bucket == expectedBucket).Requests);
        Assert.Equal(1, buckets.Sum(b => b.Requests));
    }

    [Fact]
    public void GetAll_returns_totals_and_averages_per_source_and_bucket()
    {
        // Arrange
        var store = CreateStore();

        store.Record("github", TimeSpan.FromMilliseconds(50), succeeded: true);
        store.Record("github", TimeSpan.FromMilliseconds(70), succeeded: true);
        store.Record("github", TimeSpan.FromMilliseconds(300), succeeded: false);
        store.Record("newsapi", TimeSpan.FromMilliseconds(150), succeeded: true);

        // Act
        var all = store.GetAll();

        // Assert
        Assert.Equal(["github", "newsapi"], all.Select(s => s.Source));

        var github = all[0];
        Assert.Equal(3, github.TotalRequests);
        Assert.Equal(1, github.FailedRequests);
        Assert.Equal(140, github.AverageMilliseconds, precision: 6);
        Assert.Equal(["fast", "average", "slow"], github.Buckets.Select(b => b.Bucket));
        Assert.Equal([2L, 0L, 1L], github.Buckets.Select(b => b.Requests));
        Assert.Equal([60.0, 0.0, 300.0], github.Buckets.Select(b => b.AverageMilliseconds));
    }

    [Fact]
    public void Record_from_many_threads_at_once_loses_nothing()
    {
        // Arrange
        var store = CreateStore();
        string[] sources = ["github", "newsapi", "openmeteo"];
        double[] durations = [50, 150, 250];
        const int calls = 36_000;

        // Act
        Parallel.For(0, calls, i =>
            store.Record(sources[i % 3], TimeSpan.FromMilliseconds(durations[i / 3 % 3]), succeeded: i % 2 == 0));

        // Assert
        var all = store.GetAll();
        Assert.Equal(calls, all.Sum(s => s.TotalRequests));
        Assert.Equal(calls / 2, all.Sum(s => s.FailedRequests));

        foreach (var source in all)
        {
            Assert.Equal(calls / 3, source.TotalRequests);
            Assert.Equal(150, source.AverageMilliseconds, precision: 6);
            Assert.All(source.Buckets, bucket => Assert.Equal(calls / 9, bucket.Requests));
        }
    }

    [Fact]
    public void GetSince_only_counts_recent_requests_and_failures()
    {
        // Arrange
        var store = CreateStore();

        store.Record("github", TimeSpan.FromMilliseconds(100), succeeded: false);
        _time.Advance(TimeSpan.FromMinutes(10));
        store.Record("github", TimeSpan.FromMilliseconds(400), succeeded: true);
        store.Record("github", TimeSpan.FromMilliseconds(600), succeeded: false);

        // Act
        var recent = Assert.Single(store.GetSince(_time.GetUtcNow().AddMinutes(-5)));

        // Assert
        Assert.Equal("github", recent.Source);
        Assert.Equal(2, recent.Requests);
        Assert.Equal(1, recent.FailedRequests);
        Assert.Equal(500, recent.AverageMilliseconds, precision: 6);
    }

    private InMemoryRequestStatisticsStore CreateStore() => new(Options.Create(new StatisticsOptions()), _time);
}
