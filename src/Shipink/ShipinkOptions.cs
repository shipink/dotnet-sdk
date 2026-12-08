using System;
using System.Threading;
using System.Threading.Tasks;

namespace Shipink;

/// <summary>Which Shipink API to talk to.</summary>
public enum ShipinkEnvironment
{
    /// <summary>https://api.shipink.io</summary>
    Production = 0,

    /// <summary>https://api.dev.shipink.io. Real cards do not work here; use the test cards from the docs.</summary>
    Test = 1,
}

/// <summary>Settings for <see cref="ShipinkClient"/>.</summary>
public sealed class ShipinkOptions
{
    /// <summary>Shipink panel login (e-mail).</summary>
    public string? Username { get; set; }

    /// <summary>Shipink panel password.</summary>
    public string? Password { get; set; }

    /// <summary>API to use. Ignored when <see cref="BaseUrl"/> is set.</summary>
    public ShipinkEnvironment Environment { get; set; } = ShipinkEnvironment.Production;

    /// <summary>Overrides the API address of <see cref="Environment"/>.</summary>
    public Uri? BaseUrl { get; set; }

    /// <summary>Time limit for one request. Default 30 seconds.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Time limit for creating a shipment. The API waits for the carrier for up to 45 seconds,
    /// so keep this above that. Default 60 seconds.
    /// </summary>
    public TimeSpan ShipmentTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// How many times a request is repeated when it is safe to do so: reads that fail on the network
    /// or at the gateway, and any request the API answers with a retryable code
    /// (<see cref="ShipinkErrorCodes.CarrierUnavailable"/>, <see cref="ShipinkErrorCodes.CarrierRequestTimeout"/>).
    /// Default 2. Set to 0 to turn retries off.
    /// </summary>
    public int MaxRetries { get; set; } = 2;

    // Test seams.
    internal Func<DateTimeOffset> Clock { get; set; } = static () => DateTimeOffset.UtcNow;
    internal Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = static (d, ct) => Task.Delay(d, ct);

    internal string ResolveBaseUrl()
    {
        if (BaseUrl is not null)
        {
            if (!BaseUrl.IsAbsoluteUri) throw new ArgumentException("BaseUrl must be an absolute address.", nameof(BaseUrl));
            return BaseUrl.AbsoluteUri.TrimEnd('/');
        }
        return Environment == ShipinkEnvironment.Test ? "https://api.dev.shipink.io" : "https://api.shipink.io";
    }

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(Username)) throw new ArgumentException("Shipink Username is required.", nameof(Username));
        if (string.IsNullOrEmpty(Password)) throw new ArgumentException("Shipink Password is required.", nameof(Password));
        if (Timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(Timeout));
        if (ShipmentTimeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ShipmentTimeout));
        if (MaxRetries < 0) throw new ArgumentOutOfRangeException(nameof(MaxRetries));
    }
}
