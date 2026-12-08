using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Shipink;

public sealed class RateRecipient
{
    public string? City { get; set; }
    public string? CountryCode { get; set; }
    public string? State { get; set; }
    public string? StateCode { get; set; }
    public string? Zip { get; set; }
}

/// <summary>Body of <c>POST /rates</c>. <see cref="WarehouseId"/>, <see cref="Recipient"/> and <see cref="Packages"/> are required.</summary>
public sealed class RateRequest
{
    public RateRequest()
    {
    }

    /// <summary>Rates from a warehouse to one recipient.</summary>
    public RateRequest(string warehouseId, RateRecipient recipient, params Package[] packages)
    {
        WarehouseId = warehouseId;
        Recipient.Add(recipient);
        Packages.AddRange(packages);
    }

    /// <summary>
    /// Only list services that support these payment types (<see cref="PaymentTypes"/>).
    /// Use <c>CODCash</c> / <c>CODCredit</c> to find cash-on-delivery services.
    /// </summary>
    public List<string>? PaymentType { get; set; }
    public List<Package> Packages { get; set; } = new();

    /// <summary>The API takes a list; put one recipient in it.</summary>
    public List<RateRecipient> Recipient { get; set; } = new();
    public string? WarehouseId { get; set; }
    public bool? IsReturn { get; set; }

    /// <summary>International shipments only. See <see cref="Incoterms"/>.</summary>
    public string? Incoterm { get; set; }

    /// <summary>Set for marketplace orders (e.g. Trendyol) to get that marketplace's carrier account.</summary>
    public string? SalesChannelAccountId { get; set; }
}

public sealed class Rate
{
    public string? Id { get; set; }
    public string? CarrierId { get; set; }

    /// <summary>Pass as <see cref="ShipmentCreateRequest.CarrierAccountId"/>.</summary>
    public string? CarrierAccountId { get; set; }
    public RateCarrierService? CarrierService { get; set; }
    public bool? Cheapest { get; set; }
    public bool? Fastest { get; set; }

    /// <summary>Matches the delivery option the buyer chose at checkout.</summary>
    public bool? CustomerPreference { get; set; }

    /// <summary>True while label creation at this carrier is failing; consider another carrier.</summary>
    public bool? CarrierDegraded { get; set; }

    /// <summary>False when the price is 0, which means "no price for this route", not free.</summary>
    [JsonIgnore]
    public bool HasPrice => CarrierService is { Price: > 0 };

    /// <summary>True for a Shipink agreement, which needs a <c>card_id</c> on the shipment.</summary>
    [JsonIgnore]
    public bool RequiresCard => CarrierService?.Provider == CarrierProviders.Shipink;
}

public sealed class RateCarrierService
{
    /// <summary>Pass as <see cref="ShipmentCreateRequest.CarrierServiceId"/>.</summary>
    public string? Id { get; set; }
    public string? Name { get; set; }

    /// <summary>Shipping price excluding VAT, in <see cref="Currency"/>. 0 means no price for this route.</summary>
    public decimal? Price { get; set; }
    public string? Currency { get; set; }

    /// <summary>Estimated delivery time in hours.</summary>
    public int? DeliveryTime { get; set; }

    /// <summary>See <see cref="CarrierProviders"/>.</summary>
    public string? Provider { get; set; }
    public bool? IsMarketplace { get; set; }

    /// <summary><see cref="Price"/> in TRY, for USD/EUR-priced Shipink agreements.</summary>
    public decimal? PriceTry { get; set; }

    /// <summary>Amount debited from your Shipink balance, in <see cref="Currency"/>. Shipink agreements only.</summary>
    public decimal? Charge { get; set; }

    /// <summary><see cref="Charge"/> in TRY, for USD/EUR-priced Shipink agreements.</summary>
    public decimal? ChargeTry { get; set; }
}

public static class CarrierProviders
{
    /// <summary>Shipink's agreement: charged to your balance or card.</summary>
    public const string Shipink = "shipink";

    /// <summary>Your own contract with the carrier.</summary>
    public const string User = "user";
}

public sealed class Tracking
{
    public string? Id { get; set; }
    public string? ShipmentId { get; set; }
    public string? OrderId { get; set; }

    /// <summary>See <see cref="ShipmentDirections"/>.</summary>
    public string? Direction { get; set; }
    public TrackingCarrier? Carrier { get; set; }

    /// <summary>Current status.</summary>
    public TrackingStatus? Status { get; set; }

    /// <summary>Every status so far.</summary>
    public List<TrackingStatus>? History { get; set; }
    public string? DeliveryPlannedDate { get; set; }
    public DateTimeOffset? CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

public sealed class TrackingCarrier
{
    public string? ShipmentId { get; set; }
    public string? TrackingUrl { get; set; }
}

public sealed class TrackingStatus
{
    /// <summary>See <see cref="TrackingStatusCodes"/>.</summary>
    public string? Code { get; set; }
    public string? Detail { get; set; }
    public string? Message { get; set; }
    public string? Location { get; set; }
    public DateTimeOffset? Date { get; set; }

    /// <summary>Raw status reported by the carrier.</summary>
    public CarrierStatus? Carrier { get; set; }
}

public sealed class CarrierStatus
{
    public string? Code { get; set; }
    public string? Detail { get; set; }
    public string? Message { get; set; }
}

public static class TrackingStatusCodes
{
    /// <summary>Created, not yet handed to the carrier.</summary>
    public const string Pending = "pending";
    public const string InTransit = "in-transit";

    /// <summary>Out for delivery.</summary>
    public const string InDelivery = "in-delivery";

    /// <summary>A delivery attempt failed or the parcel waits at a branch; delivery continues.</summary>
    public const string Delayed = "delayed";
    public const string Delivered = "delivered";

    /// <summary>Lost, or cannot be delivered to either party (final).</summary>
    public const string Undelivered = "undelivered";
    public const string Returned = "returned";
    public const string Canceled = "canceled";

    /// <summary>Carrier status not yet mapped.</summary>
    public const string Unknown = "unknown";
}
