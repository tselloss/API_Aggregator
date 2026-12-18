using ApiAggregator.Core.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace ApiAggregator.Core.DependencyInjection;

public static class DataSourceServiceCollectionExtensions
{
    /// <summary>
    /// Registers the source as a typed HttpClient and as a keyed IDataSource (key = client name).
    /// The infrastructure layer picks it up by that key and wraps it before the aggregator sees it.
    /// </summary>
    public static IHttpClientBuilder AddDataSourceClient<TSource>(
        this IServiceCollection services,
        Action<IServiceProvider, HttpClient> configureClient)
        where TSource : class, IDataSource
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureClient);

        // not AddHttpClient<IDataSource, TSource>: all sources would end up sharing one client name
        var builder = services.AddHttpClient<TSource>(configureClient);

        services.AddKeyedTransient<IDataSource>(
            builder.Name,
            (provider, _) => provider.GetRequiredService<TSource>());

        return builder;
    }
}
