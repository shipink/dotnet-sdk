using System;
using System.Net;
using System.Net.Http;
using System.Threading;

namespace Shipink;

/// <summary>
/// Client for the Shipink API. Thread-safe: create one and share it for the life of the application,
/// so the login token and the connections are reused.
/// </summary>
public sealed class ShipinkClient : IDisposable
{
    internal const string HttpClientName = "Shipink";

    private readonly HttpClient? _owned;

    /// <summary>Creates a client that signs in with a Shipink panel login.</summary>
    public ShipinkClient(string username, string password, ShipinkEnvironment environment = ShipinkEnvironment.Production)
        : this(new ShipinkOptions { Username = username, Password = password, Environment = environment })
    {
    }

    /// <summary>Creates a client with its own connection pool.</summary>
    public ShipinkClient(ShipinkOptions options)
        : this(CreateOwnedClient(), options ?? throw new ArgumentNullException(nameof(options)), owned: true)
    {
    }

    /// <summary>Creates a client on an <see cref="HttpClient"/> you manage. It is not disposed with this client.</summary>
    public ShipinkClient(HttpClient httpClient, ShipinkOptions options)
        : this(httpClient ?? throw new ArgumentNullException(nameof(httpClient)),
            options ?? throw new ArgumentNullException(nameof(options)), owned: false)
    {
    }

    private ShipinkClient(HttpClient httpClient, ShipinkOptions options, bool owned)
        : this(() => httpClient, options)
    {
        if (owned) _owned = httpClient;
    }

    internal ShipinkClient(Func<HttpClient> httpClient, ShipinkOptions options)
    {
        var http = new ShipinkHttp(httpClient, options);
        Orders = new OrdersResource(http);
        Shipments = new ShipmentsResource(http);
        Rates = new RatesResource(http);
        Trackings = new TrackingsResource(http);
        Addresses = new AddressBookResource(http);
        Warehouses = new WarehousesResource(http);
        Carriers = new CarriersResource(http);
        CarrierServices = new CarrierServicesResource(http);
        CarrierAccounts = new CarrierAccountsResource(http);
        Cards = new CardsResource(http);
    }

    public OrdersResource Orders { get; }
    public ShipmentsResource Shipments { get; }
    public RatesResource Rates { get; }
    public TrackingsResource Trackings { get; }

    /// <summary>The address book.</summary>
    public AddressBookResource Addresses { get; }
    public WarehousesResource Warehouses { get; }
    public CarriersResource Carriers { get; }
    public CarrierServicesResource CarrierServices { get; }
    public CarrierAccountsResource CarrierAccounts { get; }
    public CardsResource Cards { get; }

    public void Dispose() => _owned?.Dispose();

    private static HttpClient CreateOwnedClient() =>
        new(CreateHandler(), disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan };

    internal static HttpMessageHandler CreateHandler()
    {
#if NET
        return new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            // Pick up DNS changes without paying for a new connection on every call.
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
#else
        return new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
        };
#endif
    }
}
