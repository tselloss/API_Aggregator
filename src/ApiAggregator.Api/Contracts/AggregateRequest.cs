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
    [FromQuery(Name = "city")]
    [StringLength(100)]
    public string? City { get; init; }

    /// <summary>Comma separated source names, e.g. "github,newsapi". Empty means all.</summary>
    [FromQuery(Name = "sources")]
    public string? Sources { get; init; }

    [FromQuery(Name = "category")]
    public string? Category { get; init; }

    [FromQuery(Name = "from")]
    public DateTimeOffset? From { get; init; }

    [FromQuery(Name = "to")]
    public DateTimeOffset? To { get; init; }

    [FromQuery(Name = "sortBy")]
    public SortField SortBy { get; init; } = SortField.Date;

    [FromQuery(Name = "order")]
    public SortOrder Order { get; init; } = SortOrder.Desc;

    [FromQuery(Name = "page")]
    [Range(1, 1000)]
    public int Page { get; init; } = 1;

    [FromQuery(Name = "pageSize")]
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
