using ApiAggregator.Api.Contracts;
using ApiAggregator.Core.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiAggregator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/aggregate")]
public sealed class AggregationController(IAggregationService aggregation) : ControllerBase
{
    /// <summary>
    /// Data from all selected APIs, filtered, sorted and paged.
    /// </summary>
    /// <remarks>
    /// The selected APIs are called in parallel. Answers are cached for 5 minutes, so repeating a
    /// request is fast. An API that fails doesn't fail the request: it is listed in `sources` as
    /// `failed`, or as `stale` when its last good data is returned instead.
    /// </remarks>
    /// <response code="200">One page of items, plus the status of each API.</response>
    /// <response code="400">Invalid parameters, e.g. an unknown source or `from` after `to`.</response>
    /// <response code="401">Missing, invalid or expired token.</response>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<AggregateResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<AggregateResponse>> Get(
        [FromQuery] AggregateRequest request, CancellationToken cancellationToken)
    {
        var unknown = request.SourceNames()
            .Where(name => !aggregation.SourceNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (unknown.Count > 0)
        {
            ModelState.AddModelError(
                "sources",
                $"Unknown source(s): {string.Join(", ", unknown)}. Available: {string.Join(", ", aggregation.SourceNames)}.");
            return ValidationProblem(ModelState);
        }

        var result = await aggregation.AggregateAsync(request.ToQuery(), cancellationToken);

        return AggregateResponse.From(result);
    }
}
