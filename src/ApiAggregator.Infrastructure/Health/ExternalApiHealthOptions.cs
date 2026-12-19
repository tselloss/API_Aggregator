using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Infrastructure.Health;

public sealed class ExternalApiHealthOptions : IValidatableObject
{
    public const string SectionName = "HealthChecks";

    // the recent period the health check looks at
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(5);

    // a source counts as failing when more than this many percent of its calls in the window failed
    [Range(0, 99)]
    public int FailureThresholdPercent { get; set; } = 50;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Window <= TimeSpan.Zero)
        {
            yield return new ValidationResult($"{nameof(Window)} must be positive.", [nameof(Window)]);
        }
    }
}
