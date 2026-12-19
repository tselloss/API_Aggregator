using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ApiAggregator.Api.Contracts;

public sealed record HealthResponse(HealthStatus Status, IReadOnlyList<HealthCheckResponse> Checks)
{
    public static HealthResponse From(HealthReport report) => new(
        report.Status,
        report.Entries.Select(entry => new HealthCheckResponse(
            entry.Key,
            entry.Value.Status,
            entry.Value.Description,
            entry.Value.Data)).ToList());
}

public sealed record HealthCheckResponse(
    string Name,
    HealthStatus Status,
    string? Description,
    IReadOnlyDictionary<string, object> Data);
