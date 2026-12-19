using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Aggregation;
using ApiAggregator.Core.Models;
using FakeItEasy;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static ApiAggregator.Tests.TestSupport.TestItems;

namespace ApiAggregator.Tests.Core.Aggregation;

public class AggregationServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AggregateAsync_combines_items_from_every_source()
    {
        // Arrange
        var weather = FakeSource("weather", Create("Sunny", source: "weather"));
        var news = FakeSource("news", Create("Headline", source: "news"), Create("Another", source: "news"));
        var service = CreateService(weather, news);

        // Act
        var result = await service.AggregateAsync(new AggregationQuery(), Ct);

        // Assert
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(["Another", "Headline", "Sunny"], result.Items.Select(i => i.Title).Order());
        Assert.All(result.Sources, s => Assert.Equal(SourceStatus.Ok, s.Status));
        Assert.Equal([2, 1], result.Sources.OrderBy(s => s.Source).Select(s => s.ItemCount));
    }

    [Fact]
    public async Task AggregateAsync_reports_a_failing_source_and_keeps_the_others()
    {
        // Arrange
        var healthy = FakeSource("news", Create("Headline", source: "news"));
        var broken = FakeSource("github");
        A.CallTo(() => broken.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .ThrowsAsync(new HttpRequestException("Connection refused"));
        var service = CreateService(healthy, broken);

        // Act
        var result = await service.AggregateAsync(new AggregationQuery(), Ct);

        // Assert
        Assert.Equal("Headline", Assert.Single(result.Items).Title);

        var failure = Assert.Single(result.Sources, s => s.Source == "github");
        Assert.Equal(SourceStatus.Failed, failure.Status);
        Assert.Equal(0, failure.ItemCount);
        Assert.NotNull(failure.Error);
        Assert.DoesNotContain("Connection refused", failure.Error);
    }

    [Fact]
    public async Task AggregateAsync_reports_a_timeout_when_a_source_is_too_slow()
    {
        // Arrange
        var slow = FakeSource("slow");
        A.CallTo(() => slow.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .ReturnsLazily(async call =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, call.GetArgument<CancellationToken>(1));
                return new SourceData([]);
            });
        var service = CreateService(TimeSpan.FromMilliseconds(50), slow, FakeSource("fast", Create("Quick")));

        // Act
        var result = await service.AggregateAsync(new AggregationQuery(), Ct);

        // Assert
        var timedOut = Assert.Single(result.Sources, s => s.Source == "slow");
        Assert.Equal(SourceStatus.Failed, timedOut.Status);
        Assert.Contains("Timed out", timedOut.Error);
        Assert.Single(result.Items);
    }

    [Fact]
    public async Task AggregateAsync_calls_the_sources_at_the_same_time()
    {
        // Arrange
        // each source waits for the other one to start, so this only passes if they run together
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = WaitingSource("first", firstStarted, secondStarted.Task);
        var second = WaitingSource("second", secondStarted, firstStarted.Task);
        var service = CreateService(TimeSpan.FromSeconds(5), first, second);

        // Act
        var result = await service.AggregateAsync(new AggregationQuery(), Ct);

        // Assert
        Assert.All(result.Sources, s => Assert.Equal(SourceStatus.Ok, s.Status));
    }

    [Fact]
    public async Task AggregateAsync_rethrows_when_the_caller_cancels()
    {
        // Arrange
        var source = FakeSource("news");
        A.CallTo(() => source.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .ReturnsLazily(async call =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, call.GetArgument<CancellationToken>(1));
                return new SourceData([]);
            });
        var service = CreateService(TimeSpan.FromSeconds(30), source);
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        caller.CancelAfter(TimeSpan.FromMilliseconds(50));

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.AggregateAsync(new AggregationQuery(), caller.Token));
    }

    [Theory]
    [InlineData(DataFreshness.Live, SourceStatus.Ok, false)]
    [InlineData(DataFreshness.Cached, SourceStatus.Ok, true)]
    [InlineData(DataFreshness.Stale, SourceStatus.Stale, true)]
    public async Task AggregateAsync_reports_where_the_data_came_from(
        DataFreshness freshness, SourceStatus expectedStatus, bool expectedFromCache)
    {
        // Arrange
        var source = FakeSource("news");
        A.CallTo(() => source.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .Returns(new SourceData([Create("Headline")], freshness));
        var service = CreateService(source);

        // Act
        var result = await service.AggregateAsync(new AggregationQuery(), Ct);

        // Assert
        var report = Assert.Single(result.Sources);
        Assert.Equal(expectedStatus, report.Status);
        Assert.Equal(expectedFromCache, report.FromCache);
        Assert.Single(result.Items);
    }

    [Fact]
    public async Task AggregateAsync_calls_only_the_requested_sources_matching_names_ignoring_case()
    {
        // Arrange
        var weather = FakeSource("weather");
        var news = FakeSource("news");
        var github = FakeSource("github");
        var service = CreateService(weather, news, github);

        // Act
        var result = await service.AggregateAsync(new AggregationQuery { Sources = ["NEWS", "news", "GitHub"] }, Ct);

        // Assert
        Assert.Equal(["github", "news"], result.Sources.Select(s => s.Source).Order());
        A.CallTo(() => news.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => weather.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    [Fact]
    public async Task AggregateAsync_rejects_unknown_source_names()
    {
        // Arrange
        var service = CreateService(FakeSource("news"));

        // Act
        var error = await Assert.ThrowsAsync<ArgumentException>(
            () => service.AggregateAsync(new AggregationQuery { Sources = ["twitter"] }, Ct));

        // Assert
        Assert.Contains("twitter", error.Message);
    }

    private static AggregationService CreateService(params IDataSource[] sources) =>
        CreateService(TimeSpan.FromSeconds(5), sources);

    private static AggregationService CreateService(TimeSpan sourceTimeout, params IDataSource[] sources) =>
        new(
            sources,
            new ItemQueryProcessor(),
            Options.Create(new AggregationOptions { SourceTimeout = sourceTimeout }),
            TimeProvider.System,
            NullLogger<AggregationService>.Instance);

    private static IDataSource FakeSource(string name, params AggregatedItem[] items)
    {
        var source = A.Fake<IDataSource>();
        A.CallTo(() => source.Name).Returns(name);
        A.CallTo(() => source.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .Returns(new SourceData(items));
        return source;
    }

    private static IDataSource WaitingSource(string name, TaskCompletionSource started, Task waitFor)
    {
        var source = FakeSource(name);
        A.CallTo(() => source.FetchAsync(A<FetchCriteria>._, A<CancellationToken>._))
            .ReturnsLazily(async call =>
            {
                started.SetResult();
                await waitFor.WaitAsync(call.GetArgument<CancellationToken>(1));
                return new SourceData([Create(name)]);
            });
        return source;
    }
}
