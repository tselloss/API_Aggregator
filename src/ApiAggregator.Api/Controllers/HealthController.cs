using ApiAggregator.Api.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ApiAggregator.Api.Controllers;

// a controller, not MapHealthChecks: those endpoints never show up in the OpenAPI document
[ApiController]
[AllowAnonymous]
[Route("health")]
[Tags("Health")]
public sealed class HealthController(HealthCheckService health) : ControllerBase
{
    /// <summary>
    /// Health of the service and the external APIs. No token needed.
    /// </summary>
    /// <remarks>
    /// `degraded` when more than half of an API's calls failed in the last 5 minutes, otherwise
    /// `healthy`. It works from the recorded statistics, so it never calls the APIs itself.
    /// </remarks>
    /// <response code="200">Healthy or degraded; `checks` names the failing APIs.</response>
    /// <response code="503">Unhealthy.</response>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status503ServiceUnavailable, "application/json")]
    public async Task<ActionResult<HealthResponse>> Get(CancellationToken cancellationToken)
    {
        var report = await health.CheckHealthAsync(cancellationToken);
        var body = HealthResponse.From(report);

        return report.Status == HealthStatus.Unhealthy
            ? StatusCode(StatusCodes.Status503ServiceUnavailable, body)
            : body;
    }
}
