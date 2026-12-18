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
    /// Fetches every selected source in parallel and returns one filtered, sorted page.
    /// A source that fails is listed in "sources" with its status instead of failing the request.
    /// </summary>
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
