using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using ApiAggregator.Infrastructure.Monitoring;
using FakeItEasy;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace ApiAggregator.Tests.Infrastructure;

public class PerformanceAnomalyDetectorTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeLogger<PerformanceAnomalyDetector> _logger = new();
    private readonly IRequestStatisticsReader _statistics = A.Fake<IRequestStatisticsReader>();

    [Fact]
    public void Warns_when_the_last_five_minutes_are_more_than_50_percent_slower_than_overall()
    {
        // Arrange
        Given(overallMs: 100, recentRequests: 5, recentMs: 151);

        // Act
        CreateDetector().CheckNow();

        // Assert
        var warning = Assert.Single(_logger.Collector.GetSnapshot());
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains("github", warning.Message, StringComparison.Ordinal);
        A.CallTo(() => _statistics.GetSince(_time.GetUtcNow().AddMinutes(-5))).MustHaveHappenedOnceExactly();
    }

    [Theory]
    [InlineData(5, 150)] // exactly 50% higher is still fine
    [InlineData(4, 500)] // much slower, but too few requests to call it a trend
    public void Stays_quiet_at_the_threshold_or_with_too_few_requests(long recentRequests, double recentMs)
    {
        // Arrange
        Given(overallMs: 100, recentRequests, recentMs);

        // Act
        CreateDetector().CheckNow();

        // Assert
        Assert.Empty(_logger.Collector.GetSnapshot());
    }

    private void Given(double overallMs, long recentRequests, double recentMs)
    {
        A.CallTo(() => _statistics.GetAll()).Returns([new SourceStatistics("github", 100, 0, overallMs, [])]);
        A.CallTo(() => _statistics.GetSince(A<DateTimeOffset>._)).Returns([new WindowStatistics("github", recentRequests, 0, recentMs)]);
    }

    private PerformanceAnomalyDetector CreateDetector() =>
        new(_statistics, Options.Create(new AnomalyDetectionOptions()), _time, _logger);
}
