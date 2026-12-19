using ApiAggregator.Core.Abstractions;
using ApiAggregator.Infrastructure.Caching;
using ApiAggregator.Infrastructure.Health;
using ApiAggregator.Infrastructure.Http;
using ApiAggregator.Infrastructure.Monitoring;
using ApiAggregator.Infrastructure.Resilience;
using ApiAggregator.Infrastructure.Statistics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddAggregatorInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);

        services.AddOptions<StatisticsOptions>()
            .BindConfiguration(StatisticsOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<CachingOptions>()
            .BindConfiguration(CachingOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ResilienceOptions>()
            .BindConfiguration(ResilienceOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton<InMemoryRequestStatisticsStore>();
        services.TryAddSingleton<IRequestStatisticsRecorder>(p => p.GetRequiredService<InMemoryRequestStatisticsStore>());
        services.TryAddSingleton<IRequestStatisticsReader>(p => p.GetRequiredService<InMemoryRequestStatisticsStore>());

        services.AddHybridCache();

        services.AddOptions<AnomalyDetectionOptions>()
            .BindConfiguration(AnomalyDetectionOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate<IOptions<StatisticsOptions>>(
                (detection, statistics) => detection.Window <= statistics.Value.SampleRetention,
                "AnomalyDetection:Window can't be longer than Statistics:SampleRetention; older samples are already gone.")
            .ValidateOnStart();

        services.AddHostedService<PerformanceAnomalyDetector>();

        services.AddOptions<ExternalApiHealthOptions>()
            .BindConfiguration(ExternalApiHealthOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate<IOptions<StatisticsOptions>>(
                (health, statistics) => health.Window <= statistics.Value.SampleRetention,
                "HealthChecks:Window can't be longer than Statistics:SampleRetention; older samples are already gone.")
            .ValidateOnStart();

        services.AddHealthChecks().AddCheck<ExternalApisHealthCheck>("external-apis");

        return services;
    }

    /// <summary>
    /// Adds retries, timeouts, a circuit breaker and request statistics to the source's
    /// HttpClient, then exposes the source to the aggregator behind a cache.
    /// </summary>
    public static IHttpClientBuilder AsAggregatedSource(this IHttpClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var sourceName = builder.Name;

        // handlers run in the order they're added: resilience first, statistics inside it,
        // so every single attempt (retries included) gets timed
        var resilience = builder.AddStandardResilienceHandler();
        resilience.Services.AddOptions<HttpStandardResilienceOptions>(resilience.PipelineName)
            .Configure<IOptions<ResilienceOptions>>((options, settings) => settings.Value.ApplyTo(options));

        builder.AddHttpMessageHandler(provider => new StatisticsHandler(
            sourceName,
            provider.GetRequiredService<IRequestStatisticsRecorder>(),
            provider.GetRequiredService<TimeProvider>()));

        builder.Services.AddTransient<IDataSource>(provider => ActivatorUtilities.CreateInstance<CachedDataSource>(
            provider,
            provider.GetRequiredKeyedService<IDataSource>(sourceName)));

        return builder;
    }
}
