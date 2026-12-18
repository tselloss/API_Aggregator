using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Infrastructure.Monitoring;

public sealed class AnomalyDetectionOptions : IValidatableObject
{
    public const string SectionName = "AnomalyDetection";

    // how often the check runs
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(1);

    // the recent period compared with the overall average
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(5);

    // warn when the recent average is more than this many percent above the overall one
    [Range(1, 10_000)]
    public int ThresholdPercent { get; set; } = 50;

    // a couple of slow requests on their own are not a trend
    [Range(1, int.MaxValue)]
    public int MinimumSamples { get; set; } = 5;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Interval <= TimeSpan.Zero)
        {
            yield return new ValidationResult($"{nameof(Interval)} must be positive.", [nameof(Interval)]);
        }

        if (Window <= TimeSpan.Zero)
        {
            yield return new ValidationResult($"{nameof(Window)} must be positive.", [nameof(Window)]);
        }
    }
}
