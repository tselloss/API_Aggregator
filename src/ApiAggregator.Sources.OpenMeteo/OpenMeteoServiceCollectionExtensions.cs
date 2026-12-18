using ApiAggregator.Core.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace ApiAggregator.Sources.OpenMeteo;

public static class OpenMeteoServiceCollectionExtensions
{
    public static IHttpClientBuilder AddOpenMeteoSource(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<OpenMeteoOptions>()
            .BindConfiguration(OpenMeteoOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // no base address, it calls two different hosts
        return services.AddDataSourceClient<OpenMeteoDataSource>(OpenMeteoDataSource.SourceName, (_, _) => { });
    }
}
