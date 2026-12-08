using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Shipink;

// ─── Address book ───────────────────────────────────────────────────────────

public sealed class AddressBilling
{
    public string? Name { get; set; }
    public string? Surname { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? TaxId { get; set; }
    public string? Company { get; set; }
    public string? ExternalId { get; set; }
    public Address? Address { get; set; }
}

public sealed class AddressBookEntry
{
    public string? Id { get; set; }
    public string? UserId { get; set; }
    public string? Name { get; set; }
    public string? Company { get; set; }
    public string? TaxId { get; set; }
    public string? SalesChannelCustomerId { get; set; }
    public Phone? Phone { get; set; }
    public Email? Email { get; set; }
    public Address? Address { get; set; }
    public AddressBilling? Billing { get; set; }
}

/// <summary>
/// Body of <c>POST /addresses</c> and <c>PUT /addresses/{id}</c>. Creating needs <see cref="Name"/> and an
/// <see cref="Address"/> with street, city, state and country code. On update, properties left null are not changed.
/// </summary>
public sealed class AddressBookRequest
{
    public string? Name { get; set; }
    public string? Company { get; set; }
    public string? TaxId { get; set; }
    public string? SalesChannelCustomerId { get; set; }
    public Phone? Phone { get; set; }
    public Email? Email { get; set; }
    public Address? Address { get; set; }
    public AddressBilling? Billing { get; set; }
}

/// <summary>Filters for listing the address book.</summary>
public sealed class AddressBookFilter
{
    public string? Name { get; set; }

    /// <summary>Main phone number.</summary>
    public string? Phone { get; set; }

    /// <summary>Main e-mail address.</summary>
    public string? Email { get; set; }
}

// ─── Warehouses ─────────────────────────────────────────────────────────────

public sealed class Company
{
    public string? Name { get; set; }
    public string? TaxId { get; set; }
    public string? TaxOffice { get; set; }
}

/// <summary>
/// Body of <c>POST /warehouses</c> (name, person name, phone and address required) and
/// <c>PUT /warehouses/{id}</c> (properties left null are not sent).
/// </summary>
public sealed class WarehouseRequest
{
    public string? Name { get; set; }
    public string? PersonName { get; set; }
    public Company? Company { get; set; }
    public Phone? Phone { get; set; }
    public Email? Email { get; set; }
    public Address? Address { get; set; }
}

/// <summary>A sender address.</summary>
public sealed class Warehouse
{
    public string? Id { get; set; }
    public string? UserId { get; set; }
    public string? Name { get; set; }
    public string? PersonName { get; set; }
    public Company? Company { get; set; }
    public Phone? Phone { get; set; }
    public Email? Email { get; set; }
    public Address? Address { get; set; }
    public bool? Default { get; set; }
    public DateTimeOffset? CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

// ─── Carriers ───────────────────────────────────────────────────────────────

public sealed class Carrier
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? LogoUrl { get; set; }
    public string? Phone { get; set; }
    public List<string>? AvailableServices { get; set; }
}

public sealed class CarrierService
{
    public string? Id { get; set; }
    public string? CarrierId { get; set; }
    public string? Name { get; set; }

    /// <summary>Estimated delivery time in hours.</summary>
    public int? DeliveryTime { get; set; }
    public string? Description { get; set; }
    public bool? RateEndpointAvailable { get; set; }
    public CarrierServiceConditions? Conditions { get; set; }
}

public sealed class CarrierServiceConditions
{
    public DesiRange? Desi { get; set; }

    /// <summary>Supported locations, as raw JSON.</summary>
    public List<JsonElement>? Location { get; set; }
}

public sealed class DesiRange
{
    public decimal? Min { get; set; }
    public decimal? Max { get; set; }
}

public sealed class CarrierAccountService
{
    public string? Id { get; set; }
    public string? Currency { get; set; }
    public bool? LabelSupport { get; set; }
    public bool? ReturnSupport { get; set; }
    public PaymentTypeSupport? PaymentType { get; set; }

    /// <summary>Heavy-load surcharge brackets, excluding VAT.</summary>
    public List<HeavyLoadFee>? HeavyLoadFees { get; set; }
}

public sealed class HeavyLoadFee
{
    public decimal? MinKg { get; set; }
    public decimal? MaxKg { get; set; }
    public decimal? MinDesi { get; set; }
    public decimal? MaxDesi { get; set; }
    public decimal? Price { get; set; }
}

public sealed class CarrierAccount
{
    public string? Id { get; set; }
    public string? UserId { get; set; }

    /// <summary>See <see cref="CarrierProviders"/>.</summary>
    public string? Provider { get; set; }
    public string? CarrierId { get; set; }
    public string? Description { get; set; }
    public string? WarehouseId { get; set; }

    /// <summary><c>active</c> or <c>passive</c>.</summary>
    public string? Status { get; set; }
    public CarrierAccountSettings? Settings { get; set; }
    public List<CarrierAccountService>? CarrierServices { get; set; }
    public DateTimeOffset? CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

public sealed class CarrierAccountSettings
{
    public bool? IsMarketplace { get; set; }
    public decimal? Denominator { get; set; }
    public LabelSettings? Label { get; set; }
}

public sealed class LabelSettings
{
    public string? Size { get; set; }

    /// <summary>Free-text note printed on the label.</summary>
    public string? Note { get; set; }
}

// ─── Cards ──────────────────────────────────────────────────────────────────

public sealed class Card
{
    /// <summary>Pass as <see cref="ShipmentCreateRequest.CardId"/> for Shipink agreements.</summary>
    public string? Id { get; set; }
    public string? Type { get; set; }
    public string? Name { get; set; }

    /// <summary>Masked card number.</summary>
    public string? CardNumber { get; set; }
    public string? ExpireYear { get; set; }
    public string? ExpireMonth { get; set; }
    public string? HolderName { get; set; }
    public bool? Default { get; set; }
}
