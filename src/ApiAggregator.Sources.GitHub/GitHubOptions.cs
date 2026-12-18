using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Sources.GitHub;

internal sealed class GitHubOptions
{
    public const string SectionName = "Sources:GitHub";

    [Required]
    public Uri BaseAddress { get; set; } = new("https://api.github.com/");

    // optional, search allows 10 requests/min without a token and 30 with one (keep it in user-secrets)
    public string? Token { get; set; }

    // used when the request has no keyword
    [Required]
    public string DefaultQuery { get; set; } = "language:csharp";

    [Range(1, 100)]
    public int MaxResults { get; set; } = 20;

    [Required]
    public string UserAgent { get; set; } = "ApiAggregator";
}
