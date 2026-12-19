using ApiAggregator.Api.Contracts;
using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using ApiAggregator.Infrastructure.Statistics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/statistics")]
public sealed class StatisticsController(
    IAggregationService aggregation,
    IRequestStatisticsReader statistics,
    IOptions<StatisticsOptions> options) : ControllerBase
{
    /// <summary>
    /// Request count and average response time per external API.
    /// </summary>
    /// <remarks>
    /// Split into fast, average and slow buckets. Every call to an external API counts, retries
    /// included; answers served from the cache don't. APIs that weren't called yet show zeros.
    /// </remarks>
    /// <response code="200">Statistics for every registered API.</response>
    /// <response code="401">Missing, invalid or expired token.</response>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<StatisticsResponse>(StatusCodes.Status200OK, "application/json")]
    public ActionResult<StatisticsResponse> Get()
    {
        var recorded = statistics.GetAll().ToDictionary(s => s.Source, StringComparer.OrdinalIgnoreCase);

        // sources that were never called still show up, with zeros
        var sources = aggregation.SourceNames
            .Select(name => recorded.GetValueOrDefault(name) ?? new SourceStatistics(name, 0, 0, 0, []))
            .Select(ToResponse)
            .ToList();

        return new StatisticsResponse(sources);
    }

    private SourceStatisticsResponse ToResponse(SourceStatistics source)
    {
        var buckets = source.Buckets.ToDictionary(b => b.Bucket);

        return new SourceStatisticsResponse(
            source.Source,
            source.TotalRequests,
            source.FailedRequests,
            Math.Round(source.AverageMilliseconds, 1),
            Ranges().Select(range =>
            {
                var bucket = buckets.GetValueOrDefault(range.Name);
                return new BucketResponse(
                    range.Name,
                    range.Label,
                    bucket?.Requests ?? 0,
                    Math.Round(bucket?.AverageMilliseconds ?? 0, 1));
            }).ToList());
    }

    private IEnumerable<(string Name, string Label)> Ranges()
    {
        var settings = options.Value;

        yield return ("fast", $"< {settings.FastBelowMs} ms");
        yield return ("average", $"{settings.FastBelowMs}-{settings.SlowAboveMs} ms");
        yield return ("slow", $"> {settings.SlowAboveMs} ms");
    }
}
