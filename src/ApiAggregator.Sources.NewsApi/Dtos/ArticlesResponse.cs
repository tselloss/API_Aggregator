using System.Text.Json.Serialization;

namespace ApiAggregator.Sources.NewsApi.Dtos;

internal sealed class ArticlesResponse
{
    [JsonPropertyName("articles")]
    public required IReadOnlyList<Article> Articles { get; init; }
}

internal sealed class Article
{
    [JsonPropertyName("source")]
    public Publisher? Source { get; init; }

    [JsonPropertyName("author")]
    public string? Author { get; init; }

    [JsonPropertyName("title")]
    public required string Title { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("url")]
    public required Uri Url { get; init; }

    [JsonPropertyName("urlToImage")]
    public string? ImageUrl { get; init; }

    [JsonPropertyName("publishedAt")]
    public required DateTimeOffset PublishedAt { get; init; }
}

internal sealed class Publisher
{
    [JsonPropertyName("name")]
    public string? Name { get; init; }
}
