using ApiAggregator.Core.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.Monitoring;

/// <summary>
/// Every interval, compares each API's average response time over the recent window with its
/// overall average and logs a warning when the recent one is clearly higher.
/// </summary>
public sealed partial class PerformanceAnomalyDetector(
    IRequestStatisticsReader statistics,
    IOptions<AnomalyDetectionOptions> options,
    TimeProvider timeProvider,
    ILogger<PerformanceAnomalyDetector> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.Interval, timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                CheckNow();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // the host is stopping
        }
    }

    internal void CheckNow()
    {
        var settings = options.Value;
        var limit = 1 + (settings.ThresholdPercent / 100.0);

        // the overall average includes the window itself, which makes the check a bit
        // conservative: a sudden slowdown has to be clear to show up
        var overall = statistics.GetAll().ToDictionary(s => s.Source, StringComparer.OrdinalIgnoreCase);

        foreach (var recent in statistics.GetSince(timeProvider.GetUtcNow() - settings.Window))
        {
            if (recent.Requests < settings.MinimumSamples
                || !overall.TryGetValue(recent.Source, out var all)
                || all.AverageMilliseconds <= 0)
            {
                continue;
            }

            if (recent.AverageMilliseconds > all.AverageMilliseconds * limit)
            {
                LogSlowdown(
                    logger,
                    recent.Source,
                    recent.AverageMilliseconds,
                    settings.Window,
                    all.AverageMilliseconds,
                    ((recent.AverageMilliseconds / all.AverageMilliseconds) - 1) * 100);
            }
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "{Source} is slowing down: {RecentMs:F0} ms average over the last {Window}, "
            + "{OverallMs:F0} ms overall ({PercentAbove:F0}% higher)")]
    private static partial void LogSlowdown(
        ILogger logger, string source, double recentMs, TimeSpan window, double overallMs, double percentAbove);
}
