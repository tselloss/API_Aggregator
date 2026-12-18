using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Infrastructure.Statistics;

public sealed class StatisticsOptions : IValidatableObject
{
    public const string SectionName = "Statistics";

    // fast < FastBelowMs, slow > SlowAboveMs, average in between
    [Range(1, int.MaxValue)]
    public int FastBelowMs { get; set; } = 100;

    [Range(1, int.MaxValue)]
    public int SlowAboveMs { get; set; } = 200;

    // single samples are only needed for time-window queries, so they don't have to live forever
    public TimeSpan SampleRetention { get; set; } = TimeSpan.FromMinutes(15);

    [Range(1, 1_000_000)]
    public int MaxSamplesPerSource { get; set; } = 10_000;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FastBelowMs > SlowAboveMs)
        {
            yield return new ValidationResult(
                $"{nameof(FastBelowMs)} can't be greater than {nameof(SlowAboveMs)}.",
                [nameof(FastBelowMs), nameof(SlowAboveMs)]);
        }

        if (SampleRetention <= TimeSpan.Zero)
        {
            yield return new ValidationResult($"{nameof(SampleRetention)} must be positive.", [nameof(SampleRetention)]);
        }
    }
}
