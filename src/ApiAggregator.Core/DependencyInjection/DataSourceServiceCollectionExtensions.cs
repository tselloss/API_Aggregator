using ApiAggregator.Core.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace ApiAggregator.Core.DependencyInjection;

public static class DataSourceServiceCollectionExtensions
{
    /// <summary>
    /// Registers the source as a typed HttpClient and as a keyed IDataSource, both under the
    /// source name. The infrastructure layer picks it up by that key and wraps it before the
    /// aggregator sees it.
    /// </summary>
    public static IHttpClientBuilder AddDataSourceClient<TSource>(
        this IServiceCollection services,
        string sourceName,
        Action<IServiceProvider, HttpClient> configureClient)
        where TSource : class, IDataSource
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(configureClient);

        var builder = services.AddHttpClient<TSource>(sourceName, configureClient);

        services.AddKeyedTransient<IDataSource>(
            builder.Name,
            (provider, _) => provider.GetRequiredService<TSource>());

        return builder;
    }
}
