using System.ComponentModel.DataAnnotations;
using ApiAggregator.Core.Models;
using Microsoft.AspNetCore.Mvc;

namespace ApiAggregator.Api.Contracts;

public enum SortOrder
{
    Desc,
    Asc,
}

public sealed class AggregateRequest : IValidatableObject
{
    /// <summary>Keyword sent to the sources that support search.</summary>
    [FromQuery(Name = "q")]
    [StringLength(100)]
    public string? Keyword { get; init; }

    /// <summary>City for the weather forecast.</summary>
    [StringLength(100)]
    public string? City { get; init; }

    /// <summary>Comma separated source names, e.g. "github,newsapi". Empty means all.</summary>
    public string? Sources { get; init; }

    public string? Category { get; init; }

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }

    public SortField SortBy { get; init; } = SortField.Date;

    public SortOrder Order { get; init; } = SortOrder.Desc;

    [Range(1, 1000)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;

    public IReadOnlyList<string> SourceNames() =>
        Sources?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    public AggregationQuery ToQuery() => new()
    {
        Criteria = new FetchCriteria(Keyword?.Trim(), City?.Trim()),
        Sources = SourceNames(),
        Category = Category,
        From = From,
        To = To,
        SortBy = SortBy,
        SortDirection = Order == SortOrder.Asc ? SortDirection.Ascending : SortDirection.Descending,
        Page = Page,
        PageSize = PageSize,
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From > To)
        {
            yield return new ValidationResult("'from' must be before 'to'.", [nameof(From), nameof(To)]);
        }
    }
}
