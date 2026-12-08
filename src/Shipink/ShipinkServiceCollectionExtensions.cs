using System;
using System.Net.Http;
using System.Threading;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shipink;

namespace Microsoft.Extensions.DependencyInjection;

public static class ShipinkServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ShipinkClient"/> as a singleton on top of <see cref="IHttpClientFactory"/>.
    /// </summary>
    /// <returns>The HTTP client builder, for adding your own handlers (logging, resilience).</returns>
    public static IHttpClientBuilder AddShipink(this IServiceCollection services, Action<ShipinkOptions> configure)
    {
        if (services is null) throw new ArgumentNullException(nameof(services));
        if (configure is null) throw new ArgumentNullException(nameof(configure));

        services.AddOptions<ShipinkOptions>().Configure(configure);

        var builder = services
            .AddHttpClient(ShipinkClient.HttpClientName, static c => c.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(static () => ShipinkClient.CreateHandler());

        services.TryAddSingleton(static sp =>
        {
            var factory = sp.GetRequiredService<IHttpClientFactory>();
            return new ShipinkClient(
                () => factory.CreateClient(ShipinkClient.HttpClientName),
                sp.GetRequiredService<IOptions<ShipinkOptions>>().Value);
        });

        return builder;
    }
}
