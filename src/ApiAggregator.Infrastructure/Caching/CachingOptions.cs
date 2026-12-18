using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Infrastructure.Caching;

public sealed class CachingOptions : IValidatableObject
{
    public const string SectionName = "Caching";

    // how long a response is reused before the api is called again
    public TimeSpan FreshFor { get; set; } = TimeSpan.FromMinutes(5);

    // how long the last good response is kept around as a fallback for when the api is down
    public TimeSpan KeepLastGoodFor { get; set; } = TimeSpan.FromHours(6);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FreshFor <= TimeSpan.Zero)
        {
            yield return new ValidationResult($"{nameof(FreshFor)} must be positive.", [nameof(FreshFor)]);
        }

        if (KeepLastGoodFor < FreshFor)
        {
            yield return new ValidationResult(
                $"{nameof(KeepLastGoodFor)} can't be shorter than {nameof(FreshFor)}.",
                [nameof(KeepLastGoodFor), nameof(FreshFor)]);
        }
    }
}
