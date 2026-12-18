using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using ApiAggregator.Core.Scoring;
using ApiAggregator.Sources.GitHub.Dtos;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Sources.GitHub;

internal sealed class GitHubDataSource(HttpClient httpClient, IOptions<GitHubOptions> options) : IDataSource
{
    public const string SourceName = "github";
    public const string Category = "repositories";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
    };

    private readonly GitHubOptions _options = options.Value;

    public string Name => SourceName;

    public async Task<SourceData> FetchAsync(FetchCriteria criteria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        var response = await httpClient.GetFromJsonAsync<RepositorySearchResponse>(
            BuildSearchUri(criteria.Keyword), JsonOptions, cancellationToken);

        var repositories = response?.Items ?? [];
        var items = repositories
            .Select((repository, index) => ToItem(repository, RankScore.From(index, repositories.Count)))
            .ToList();

        return new SourceData(items);
    }

    private string BuildSearchUri(string? keyword)
    {
        var query = $"per_page={_options.MaxResults}";

        if (string.IsNullOrWhiteSpace(keyword))
        {
            // no keyword, so just return the most starred repos
            return $"search/repositories?q={Uri.EscapeDataString(_options.DefaultQuery)}&sort=stars&order=desc&{query}";
        }

        return $"search/repositories?q={Uri.EscapeDataString(keyword.Trim())}&{query}";
    }

    private static AggregatedItem ToItem(Repository repository, double relevance) => new()
    {
        Source = SourceName,
        Category = Category,
        Title = repository.FullName,
        Description = repository.Description,
        Url = repository.HtmlUrl,
        Timestamp = repository.PushedAt ?? repository.CreatedAt,
        Relevance = relevance,
        Metadata = new Dictionary<string, string>
        {
            ["stars"] = repository.Stars.ToString(CultureInfo.InvariantCulture),
            ["forks"] = repository.Forks.ToString(CultureInfo.InvariantCulture),
            ["language"] = repository.Language ?? "",
        },
    };
}
