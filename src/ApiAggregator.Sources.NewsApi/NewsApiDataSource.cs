using System.Net.Http.Json;
using System.Text.Json;
using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using ApiAggregator.Core.Scoring;
using ApiAggregator.Sources.NewsApi.Dtos;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Sources.NewsApi;

internal sealed class NewsApiDataSource(HttpClient httpClient, IOptions<NewsApiOptions> options) : IDataSource
{
    public const string SourceName = "newsapi";
    public const string Category = "news";

    // NewsAPI keeps deleted articles in the results with this title
    private const string RemovedTitle = "[Removed]";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
    };

    private readonly NewsApiOptions _options = options.Value;

    public string Name => SourceName;

    public async Task<SourceData> FetchAsync(FetchCriteria criteria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new InvalidOperationException(
                $"NewsAPI key is not set. Add it as {NewsApiOptions.SectionName}:ApiKey in user-secrets.");
        }

        var response = await httpClient.GetFromJsonAsync<ArticlesResponse>(
            BuildUri(criteria.Keyword), JsonOptions, cancellationToken);

        var articles = (response?.Articles ?? [])
            .Where(article => article.Title != RemovedTitle)
            .ToList();

        var items = articles
            .Select((article, index) => ToItem(article, RankScore.From(index, articles.Count)))
            .ToList();

        return new SourceData(items);
    }

    private string BuildUri(string? keyword)
    {
        var size = $"pageSize={_options.MaxResults}";

        return string.IsNullOrWhiteSpace(keyword)
            ? $"top-headlines?country={_options.Country}&{size}"
            : $"everything?q={Uri.EscapeDataString(keyword.Trim())}&language={_options.Language}&sortBy=relevancy&{size}";
    }

    private static AggregatedItem ToItem(Article article, double relevance) => new()
    {
        Source = SourceName,
        Category = Category,
        Title = article.Title,
        Description = article.Description,
        Url = article.Url,
        Timestamp = article.PublishedAt,
        Relevance = relevance,
        Metadata = new Dictionary<string, string>
        {
            ["publisher"] = article.Source?.Name ?? "",
            ["author"] = article.Author ?? "",
            ["imageUrl"] = article.ImageUrl ?? "",
        },
    };
}
