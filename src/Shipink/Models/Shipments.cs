using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shipink;

public sealed class SalesInvoice
{
    public string? Id { get; set; }
    public string? No { get; set; }
    public DateTimeOffset? Date { get; set; }
    public string? Url { get; set; }
}

/// <summary>Carrier-side identifiers and settings of a shipment.</summary>
public sealed class ShipmentCarrier
{
    /// <summary>The carrier's own shipment / tracking number.</summary>
    public string? ShipmentId { get; set; }
    public string? TrackingUrl { get; set; }
    public string? InvoiceId { get; set; }
    public string? WaybillId { get; set; }
    public string? CarrierId { get; set; }
    public string? CarrierServiceId { get; set; }
    public string? CarrierAccountId { get; set; }
    public string? ShipmentType { get; set; }
    public string? Language { get; set; }
    public ShipmentCarrierSettings? Settings { get; set; }
}

public sealed class ShipmentCarrierSettings
{
    public bool? SystemAccount { get; set; }
    public decimal? Denominator { get; set; }
    public bool? IsMarketplace { get; set; }
    public string? LabelIdRange { get; set; }
    public bool? LabelSupport { get; set; }
    public bool? ReturnSupport { get; set; }
    public PaymentTypeSupport? PaymentType { get; set; }
}

/// <summary>Sender or recipient of a shipment.</summary>
public sealed class ShipmentParty
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? TaxId { get; set; }
    public string? TaxOffice { get; set; }
    public string? Company { get; set; }
    public Email? Email { get; set; }
    public Phone? Phone { get; set; }
    public Address? Address { get; set; }
    public Address? ReturnAddress { get; set; }
}

public sealed class ShipmentItem
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Category { get; set; }
    public int? Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public string? Origin { get; set; }
    public string? HsCode { get; set; }
    public string? Sku { get; set; }
    public decimal? Weight { get; set; }
    public Dimensions? Dimensions { get; set; }
}

public sealed class ShipmentTracking
{
    /// <summary>Tracking number to pass to <c>Trackings.GetAsync</c>.</summary>
    public string? Id { get; set; }
    public string? Url { get; set; }
    public DateTimeOffset? EstimatedDeliveryAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>See <see cref="TrackingStatusCodes"/>.</summary>
    public string? Status { get; set; }
}

public sealed class ShipmentRate
{
    /// <summary>Estimated shipping price, excluding VAT.</summary>
    public decimal? EstimatedPrice { get; set; }
    public decimal? EstimatedWeight { get; set; }
    public DateTimeOffset? EstimatedAt { get; set; }

    /// <summary>Price the carrier reported, excluding VAT.</summary>
    public decimal? ActualPrice { get; set; }
    public decimal? ActualWeight { get; set; }

    /// <summary>Heavy-load surcharge, excluding VAT. Only on Shipink agreements when one applies.</summary>
    public decimal? HeavyLoadFee { get; set; }
}

public sealed class ShipmentExtras
{
    public string? SignatureConfirmation { get; set; }
    public bool? JustDocument { get; set; }
    public bool? AddressValidation { get; set; }
    public bool? NightDelivery { get; set; }
    public bool? SaturdayDelivery { get; set; }
    public bool? HasAlcohol { get; set; }
    public bool? CarbonNeutral { get; set; }
}

public sealed class ShipmentLabel
{
    public string? Id { get; set; }

    /// <summary><c>ready</c> once the label can be downloaded.</summary>
    public string? Process { get; set; }
    public DateTimeOffset? ReadyAt { get; set; }

    /// <summary>Download link. Returns 404 until <see cref="Process"/> is <c>ready</c>.</summary>
    public string? Pdf { get; set; }
    public string? Png { get; set; }
    public string? Zpl { get; set; }

    [JsonIgnore]
    public bool IsReady => Process == "ready";
}

public sealed class DocumentLink
{
    public string? Url { get; set; }
}

public sealed class ShipmentDocument
{
    public List<ShipmentLabel>? Labels { get; set; }
    public DocumentLink? CustomsDeclaration { get; set; }
    public SalesInvoice? SalesInvoice { get; set; }

    /// <summary>Proforma data, as raw JSON.</summary>
    public JsonElement? Proforma { get; set; }

    /// <summary>ETGB information form. Only for exports from Turkey.</summary>
    public DocumentLink? EtgbForm { get; set; }
}

public sealed class ShipmentCustoms
{
    /// <summary>See <see cref="Incoterms"/>.</summary>
    public string? Incoterm { get; set; }

    /// <summary>Customs fields the docs do not describe.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Other { get; set; }
}

/// <summary>Who pays, or what is collected on delivery. Set it on a shipment to make it cash on delivery.</summary>
public sealed class ShipmentPayment
{
    /// <summary>Defaults to the order currency.</summary>
    public string? Currency { get; set; }

    /// <summary>Amount to collect from the recipient.</summary>
    public decimal? Amount { get; set; }

    /// <summary>See <see cref="PaymentTypes"/>.</summary>
    public string? Type { get; set; }
}

/// <summary>
/// Body of <c>POST /shipments</c>. <see cref="OrderId"/>, <see cref="CarrierServiceId"/>,
/// <see cref="CarrierAccountId"/>, <see cref="WarehouseId"/> and <see cref="Packages"/> are required.
/// </summary>
public sealed class ShipmentCreateRequest
{
    public string? OrderId { get; set; }

    /// <summary><c>carrier_service.id</c> of the chosen rate.</summary>
    public string? CarrierServiceId { get; set; }

    /// <summary><c>carrier_account_id</c> of the chosen rate.</summary>
    public string? CarrierAccountId { get; set; }
    public string? WarehouseId { get; set; }

    /// <summary>See <see cref="ShipmentDirections"/>. Outgoing when omitted.</summary>
    public string? Direction { get; set; }

    /// <summary>Required when the carrier account is a Shipink agreement (rate provider <c>shipink</c>).</summary>
    public string? CardId { get; set; }
    public List<Package> Packages { get; set; } = new();

    /// <summary>Set for a cash-on-delivery shipment; leave null for a normal sender-paid one.</summary>
    public ShipmentPayment? Payment { get; set; }

    /// <summary>International shipments only. See <see cref="Incoterms"/>.</summary>
    public string? Incoterm { get; set; }
    public SalesInvoice? SalesInvoice { get; set; }
    public bool? CreateInvoice { get; set; }
    public ShipmentExtras? Extras { get; set; }
}

public sealed class Shipment
{
    public string? Id { get; set; }
    public string? UserId { get; set; }
    public string? OrderId { get; set; }
    public ShipmentCarrier? Carrier { get; set; }
    public string? Content { get; set; }
    public string? Language { get; set; }
    public string? Note { get; set; }
    public List<Package>? Packages { get; set; }
    public ShipmentParty? Sender { get; set; }
    public ShipmentParty? Recipient { get; set; }
    public List<ShipmentItem>? Items { get; set; }
    public ShipmentPayment? Payment { get; set; }
    public ShipmentCustoms? Customs { get; set; }
    public ShipmentExtras? Extras { get; set; }
    public ShipmentDocument? Document { get; set; }
    public ShipmentTracking? Tracking { get; set; }
    public ShipmentRate? Rate { get; set; }
    public string? Direction { get; set; }
    public string? Source { get; set; }
    public bool? Async { get; set; }
    public bool? CreateInvoice { get; set; }
    public DateTimeOffset? ShippedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public DateTimeOffset? CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}
