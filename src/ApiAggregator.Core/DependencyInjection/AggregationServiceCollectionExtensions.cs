using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Aggregation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ApiAggregator.Core.DependencyInjection;

public static class AggregationServiceCollectionExtensions
{
    public static IServiceCollection AddAggregation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);

        services.AddOptions<AggregationOptions>()
            .BindConfiguration(AggregationOptions.SectionName)
            .Validate(options => options.SourceTimeout > TimeSpan.Zero, "Aggregation:SourceTimeout must be positive.")
            .ValidateOnStart();

        services.TryAddSingleton<IItemQueryProcessor, ItemQueryProcessor>();

        // scoped because the sources it receives hold typed HttpClients
        services.TryAddScoped<IAggregationService, AggregationService>();

        return services;
    }
}
