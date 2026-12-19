using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using ApiAggregator.Infrastructure.Health;
using FakeItEasy;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace ApiAggregator.Tests.Infrastructure;

public class ExternalApisHealthCheckTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));
    private readonly IRequestStatisticsReader _statistics = A.Fake<IRequestStatisticsReader>();

    [Fact]
    public async Task Is_degraded_when_most_recent_calls_to_a_source_failed()
    {
        // Arrange
        Given(new WindowStatistics("github", 4, 3, 100), new WindowStatistics("newsapi", 4, 0, 100));

        // Act
        var result = await CheckAsync();

        // Assert
        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Contains("github", result.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("newsapi", result.Description, StringComparison.Ordinal);
        A.CallTo(() => _statistics.GetSince(_time.GetUtcNow().AddMinutes(-5))).MustHaveHappenedOnceExactly();
    }

    [Theory]
    [InlineData(4, 2)] // exactly 50% failed is still fine
    [InlineData(0, 0)] // no recent calls
    public async Task Stays_healthy_at_the_threshold_or_without_recent_calls(long requests, long failed)
    {
        // Arrange
        Given(new WindowStatistics("github", requests, failed, 100));

        // Act
        var result = await CheckAsync();

        // Assert
        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    private void Given(params WindowStatistics[] recent) =>
        A.CallTo(() => _statistics.GetSince(A<DateTimeOffset>._)).Returns(recent);

    private Task<HealthCheckResult> CheckAsync() =>
        new ExternalApisHealthCheck(_statistics, Options.Create(new ExternalApiHealthOptions()), _time)
            .CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);
}
