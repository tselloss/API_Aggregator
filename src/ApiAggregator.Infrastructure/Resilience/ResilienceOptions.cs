using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Http.Resilience;

namespace ApiAggregator.Infrastructure.Resilience;

public sealed class ResilienceOptions : IValidatableObject
{
    public const string SectionName = "Resilience";

    [Range(1, 10)]
    public int MaxRetries { get; set; } = 2;

    // first retry delay, grows exponentially with jitter
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMilliseconds(300);

    public TimeSpan AttemptTimeout { get; set; } = TimeSpan.FromSeconds(3);

    // keep below Aggregation:SourceTimeout, so a slow api fails here first and the
    // cache can still fall back to the last good data
    public TimeSpan TotalTimeout { get; set; } = TimeSpan.FromSeconds(8);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (RetryDelay < TimeSpan.Zero)
        {
            yield return new ValidationResult($"{nameof(RetryDelay)} can't be negative.", [nameof(RetryDelay)]);
        }

        if (AttemptTimeout <= TimeSpan.Zero || AttemptTimeout >= TotalTimeout)
        {
            yield return new ValidationResult(
                $"{nameof(AttemptTimeout)} must be positive and shorter than {nameof(TotalTimeout)}.",
                [nameof(AttemptTimeout), nameof(TotalTimeout)]);
        }
    }

    internal void ApplyTo(HttpStandardResilienceOptions options)
    {
        options.Retry.MaxRetryAttempts = MaxRetries;
        options.Retry.Delay = RetryDelay;
        options.AttemptTimeout.Timeout = AttemptTimeout;
        options.TotalRequestTimeout.Timeout = TotalTimeout;

        // Polly requires the sampling window to be at least twice the attempt timeout
        var minimumSampling = AttemptTimeout * 2;
        if (options.CircuitBreaker.SamplingDuration < minimumSampling)
        {
            options.CircuitBreaker.SamplingDuration = minimumSampling;
        }
    }
}
