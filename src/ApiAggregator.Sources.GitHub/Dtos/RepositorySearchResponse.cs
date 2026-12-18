using System.Text.Json.Serialization;

namespace ApiAggregator.Sources.GitHub.Dtos;

internal sealed class RepositorySearchResponse
{
    [JsonPropertyName("items")]
    public required IReadOnlyList<Repository> Items { get; init; }
}

internal sealed class Repository
{
    [JsonPropertyName("full_name")]
    public required string FullName { get; init; }

    [JsonPropertyName("html_url")]
    public required Uri HtmlUrl { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("stargazers_count")]
    public int Stars { get; init; }

    [JsonPropertyName("forks_count")]
    public int Forks { get; init; }

    [JsonPropertyName("language")]
    public string? Language { get; init; }

    [JsonPropertyName("created_at")]
    public required DateTimeOffset CreatedAt { get; init; }

    [JsonPropertyName("pushed_at")]
    public DateTimeOffset? PushedAt { get; init; }
}
