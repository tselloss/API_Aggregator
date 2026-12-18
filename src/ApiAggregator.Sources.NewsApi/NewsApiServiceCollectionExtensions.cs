using ApiAggregator.Core.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Sources.NewsApi;

public static class NewsApiServiceCollectionExtensions
{
    public static IHttpClientBuilder AddNewsApiSource(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<NewsApiOptions>()
            .BindConfiguration(NewsApiOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services.AddDataSourceClient<NewsApiDataSource>(NewsApiDataSource.SourceName, (provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<NewsApiOptions>>().Value;

            client.BaseAddress = options.BaseAddress;
            client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);

            // header rather than ?apiKey= so the key doesn't end up in logged urls
            if (!string.IsNullOrWhiteSpace(options.ApiKey))
            {
                client.DefaultRequestHeaders.Add("X-Api-Key", options.ApiKey);
            }
        });
    }
}
