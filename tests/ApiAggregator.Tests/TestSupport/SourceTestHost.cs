using ApiAggregator.Core.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApiAggregator.Tests.TestSupport;

/// <summary>
/// Builds a source through its real DI registration, with the network replaced by the stub.
/// </summary>
internal static class SourceTestHost
{
    public static IDataSource Create(
        Func<IServiceCollection, IHttpClientBuilder> register,
        StubHttpMessageHandler network,
        IDictionary<string, string?>? settings = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(
            new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build());

        var client = register(services).ConfigurePrimaryHttpMessageHandler(() => network);

        var provider = services.BuildServiceProvider(validateScopes: true);
        return provider.GetRequiredKeyedService<IDataSource>(client.Name);
    }
}
