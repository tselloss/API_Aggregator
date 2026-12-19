using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ApiAggregator.Core.Models;
using Microsoft.AspNetCore.Mvc;

namespace ApiAggregator.Api.Contracts;

public enum SortOrder
{
    Desc,
    Asc,
}

// [Description] and [DefaultValue] are what Swagger shows for each parameter
public sealed class AggregateRequest : IValidatableObject
{
    [FromQuery(Name = "q")]
    [StringLength(100)]
    [Description("Search keyword, e.g. `dotnet`.")]
    public string? Keyword { get; init; }

    [FromQuery(Name = "city")]
    [StringLength(100)]
    [Description("City for the weather, e.g. `London`. Default: Athens.")]
    public string? City { get; init; }

    [FromQuery(Name = "sources")]
    [Description("APIs to call. None selected means all.")]
    public string[]? Sources { get; init; }

    [FromQuery(Name = "category")]
    [Description("Only items of this category.")]
    public string? Category { get; init; }

    [FromQuery(Name = "from")]
    [Description("Only items from this time on, e.g. `2026-12-18`.")]
    public DateTimeOffset? From { get; init; }

    [FromQuery(Name = "to")]
    [Description("Only items up to this time.")]
    public DateTimeOffset? To { get; init; }

    [FromQuery(Name = "sortBy")]
    [DefaultValue(SortField.Date)]
    [Description("What to sort by.")]
    public SortField SortBy { get; init; } = SortField.Date;

    [FromQuery(Name = "order")]
    [DefaultValue(SortOrder.Desc)]
    [Description("Sort direction.")]
    public SortOrder Order { get; init; } = SortOrder.Desc;

    [FromQuery(Name = "page")]
    [Range(1, 1000)]
    [DefaultValue(1)]
    [Description("Page number, from 1.")]
    public int Page { get; init; } = 1;

    [FromQuery(Name = "pageSize")]
    [Range(1, 100)]
    [DefaultValue(20)]
    [Description("Items per page.")]
    public int PageSize { get; init; } = 20;

    // both sources=a&sources=b and sources=a,b
    public IReadOnlyList<string> SourceNames() =>
        (Sources ?? []).SelectMany(value =>
            value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToList();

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
