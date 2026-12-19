using ApiAggregator.Core.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.Health;

/// <summary>
/// Degraded when most of an API's recent calls failed. Works from the recorded statistics, so
/// polling it never costs an API call (GitHub only allows 10 searches a minute). Never Unhealthy:
/// one API being down doesn't stop the aggregator, and a restart wouldn't fix it.
/// </summary>
internal sealed class ExternalApisHealthCheck(
    IRequestStatisticsReader statistics,
    IOptions<ExternalApiHealthOptions> options,
    TimeProvider timeProvider) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        var data = new Dictionary<string, object>();
        var failing = new List<string>();

        foreach (var recent in statistics.GetSince(timeProvider.GetUtcNow() - settings.Window))
        {
            // no calls lately (or all served from the cache): nothing to judge
            if (recent.Requests == 0)
            {
                continue;
            }

            var failedPercent = 100.0 * recent.FailedRequests / recent.Requests;
            var isFailing = failedPercent > settings.FailureThresholdPercent;

            if (isFailing)
            {
                failing.Add(recent.Source);
            }

            data[recent.Source] = new SourceHealth(isFailing ? "failing" : "ok", recent.Requests, recent.FailedRequests);
        }

        var result = failing.Count == 0
            ? HealthCheckResult.Healthy($"No external API is failing (last {settings.Window}).", data)
            : HealthCheckResult.Degraded(
                $"Most calls failed in the last {settings.Window}: {string.Join(", ", failing)}.", data: data);

        return Task.FromResult(result);
    }

    internal sealed record SourceHealth(string Status, long Requests, long FailedRequests);
}
