using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Sources.NewsApi;

internal sealed class NewsApiOptions
{
    public const string SectionName = "Sources:NewsApi";

    [Required]
    public Uri BaseAddress { get; set; } = new("https://newsapi.org/v2/");

    // free key from newsapi.org, keep it in user-secrets
    public string? ApiKey { get; set; }

    // top headlines for this country when there's no keyword
    [Required]
    [StringLength(2, MinimumLength = 2)]
    public string Country { get; set; } = "us";

    [Required]
    public string Language { get; set; } = "en";

    [Range(1, 100)]
    public int MaxResults { get; set; } = 20;

    [Required]
    public string UserAgent { get; set; } = "ApiAggregator";
}
