using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Shipink;

public sealed class Address
{
    public string? Street { get; set; }

    /// <summary>District, e.g. <c>Maltepe</c>.</summary>
    public string? City { get; set; }
    public string? CityCode { get; set; }

    /// <summary>Province, e.g. <c>İstanbul</c>.</summary>
    public string? State { get; set; }
    public string? StateCode { get; set; }
    public string? Zip { get; set; }
    public string? Country { get; set; }

    /// <summary>ISO 3166-1 alpha-2, e.g. <c>TR</c>.</summary>
    public string? CountryCode { get; set; }
    public string? TaxId { get; set; }
    public string? ExternalId { get; set; }

    /// <summary>Address validation status.</summary>
    public string? Status { get; set; }
}

public sealed class Email
{
    public string? Main { get; set; }
    public string? Work { get; set; }
}

public sealed class Phone
{
    /// <summary>Include the country code, e.g. <c>905321234567</c>.</summary>
    public string? Main { get; set; }
    public string? Work { get; set; }
    public string? Cell { get; set; }
    public string? Code { get; set; }
}

public sealed class Dimensions
{
    public decimal? Length { get; set; }
    public decimal? Width { get; set; }
    public decimal? Height { get; set; }
}

public sealed class Package
{
    public decimal Weight { get; set; }

    /// <summary><c>kg</c> or <c>lb</c>.</summary>
    public string? WeightUnit { get; set; } = "kg";
    public decimal? Length { get; set; }
    public decimal? Width { get; set; }
    public decimal? Height { get; set; }

    /// <summary><c>cm</c> or <c>in</c>.</summary>
    public string? DimensionUnit { get; set; } = "cm";
}

/// <summary>Which payment types a carrier service supports.</summary>
public sealed class PaymentTypeSupport
{
    public bool? Sender { get; set; }
    public bool? Recipient { get; set; }
    public bool? CodCash { get; set; }
    public bool? CodCredit { get; set; }
}

/// <summary>Values of <see cref="ShipmentPayment.Type"/> and <see cref="RateRequest.PaymentType"/>.</summary>
public static class PaymentTypes
{
    /// <summary>Shipping is paid by the sender (default).</summary>
    public const string Sender = "Sender";

    /// <summary>Shipping is paid by the recipient.</summary>
    public const string Recipient = "Recipient";

    /// <summary>Cash on delivery, collected in cash.</summary>
    public const string CodCash = "CODCash";

    /// <summary>Cash on delivery, collected by card.</summary>
    public const string CodCredit = "CODCredit";
}

public static class ShipmentDirections
{
    /// <summary>Standard delivery.</summary>
    public const string Outgoing = "outgoing";

    /// <summary>Return shipment.</summary>
    public const string Incoming = "incoming";
}

/// <summary>Delivery terms for international shipments.</summary>
public static class Incoterms
{
    /// <summary>The sender pays duties and taxes.</summary>
    public const string Ddp = "DDP";

    /// <summary>The recipient pays duties and taxes.</summary>
    public const string Dap = "DAP";
}

/// <summary>One page of a list.</summary>
public sealed class PagedList<T>
{
    internal PagedList(IReadOnlyList<T> items, int? total, int page, int limit)
    {
        Items = items;
        Total = total;
        Page = page;
        Limit = limit;
    }

    public IReadOnlyList<T> Items { get; }

    /// <summary>Number of items across all pages, when the API reports it.</summary>
    public int? Total { get; }
    public int Page { get; }
    public int Limit { get; }

    /// <summary>Whether another page follows.</summary>
    public bool HasMore => Items.Count > 0 && (Total is int t ? (long)Page * Limit < t : Items.Count >= Limit);
}

internal sealed class Envelope<T>
{
    public bool? Success { get; set; }
    public Meta? Meta { get; set; }
    public T? Data { get; set; }
}

internal sealed class Meta
{
    public int? Status { get; set; }
    public string? Code { get; set; }
    public string? Message { get; set; }
    public int? Total { get; set; }
    public List<ShipinkErrorDetail>? Details { get; set; }
}

/// <summary>Every error shape the API and its gateway produce, in one type.</summary>
internal sealed class ErrorBody
{
    public bool? Success { get; set; }
    public Meta? Meta { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }
    public string? ErrorDescription { get; set; }
}

internal sealed class TokenRequest
{
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? RefreshToken { get; set; }
}

internal sealed class TokenBody
{
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public int? ExpiresIn { get; set; }
    public string? Error { get; set; }
    public string? ErrorDescription { get; set; }
    public string? Message { get; set; }
    public Meta? Meta { get; set; }
    public TokenBody? Data { get; set; }
}
