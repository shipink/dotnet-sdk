using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Shipink;

public sealed class SalesChannel
{
    /// <summary>Sales channel the order comes from, e.g. <c>shopify</c>.</summary>
    public string? Id { get; set; }

    /// <summary>Your sales channel account the order belongs to.</summary>
    public string? AccountId { get; set; }
    public string? OrderId { get; set; }
    public string? OrderNumber { get; set; }
    public string? DeliveryOption { get; set; }
    public string? Name { get; set; }
    public string? Url { get; set; }
    public string? Logo { get; set; }
    public bool? MarkAsPaid { get; set; }
    public string? BrandColor { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public bool? UseCarrierTrackingPage { get; set; }
    public bool? UseCarrierShipmentId { get; set; }
    public bool? UseCarrierShipmentIdLocked { get; set; }
    public bool? IsMarketplace { get; set; }
}

public sealed class Customer
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Company { get; set; }
    public string? TaxId { get; set; }
    public string? TaxOffice { get; set; }
    public Email? Email { get; set; }
    public Phone? Phone { get; set; }
    public Address? Address { get; set; }
}

public sealed class OrderItem
{
    public string? Id { get; set; }
    public string? SalesChannelItemId { get; set; }
    public string? SalesChannelProductId { get; set; }
    public string? SalesChannelProductVariantId { get; set; }
    public string? ExternalId { get; set; }
    public string? Name { get; set; }
    public int Quantity { get; set; } = 1;
    public string? Category { get; set; }

    /// <summary>Unit price.</summary>
    public decimal Price { get; set; }
    public decimal? Total { get; set; }

    /// <summary>Customs tariff number.</summary>
    public string? HsCode { get; set; }

    /// <summary>Country of origin code.</summary>
    public string? Origin { get; set; }
    public string? Sku { get; set; }
    public string? Image { get; set; }
    public decimal? Weight { get; set; }
    public Dimensions? Dimensions { get; set; }
    public string? Status { get; set; }
    public decimal? Discount { get; set; }
    public decimal? Tax { get; set; }
    public decimal? TaxRate { get; set; }
}

public sealed class OrderPayment
{
    /// <summary>See <see cref="OrderPaymentMethods"/>.</summary>
    public string? Method { get; set; }

    /// <summary><c>pending</c>, <c>completed</c> or <c>unknown</c>.</summary>
    public string? Status { get; set; }

    /// <summary>Only for cash on delivery: <c>cash</c> or <c>credit-card</c>.</summary>
    public string? Type { get; set; }
}

public static class OrderPaymentMethods
{
    public const string CreditCard = "credit-card";
    public const string BankTransfer = "bank-transfer";
    public const string CashOnDelivery = "cash-on-delivery";
}

public sealed class OrderBilling
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Surname { get; set; }
    public string? Company { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? TaxId { get; set; }
    public decimal? SubTotal { get; set; }

    /// <summary>Shipping fee, excluding VAT.</summary>
    public decimal? Shipping { get; set; }

    /// <summary>VAT rate (%) for <see cref="Shipping"/>. 20 when omitted.</summary>
    public int? ShippingTaxRate { get; set; }
    public decimal? Tax { get; set; }
    public decimal? Discount { get; set; }
    public decimal? Total { get; set; }
    public string? Currency { get; set; }
    public string? ExternalId { get; set; }
    public Address? Address { get; set; }
    public string? InvoiceStatus { get; set; }
}

/// <summary>Body of <c>POST /orders</c>. <see cref="Customer"/>, <see cref="Items"/>, <see cref="Currency"/> and <see cref="Price"/> are required.</summary>
public sealed class OrderCreateRequest
{
    public SalesChannel? SalesChannel { get; set; }
    public Customer? Customer { get; set; }
    public List<OrderItem> Items { get; set; } = new();
    public string? Note { get; set; }
    public string? Language { get; set; }

    /// <summary>e.g. <c>TRY</c>.</summary>
    public string? Currency { get; set; }
    public decimal Price { get; set; }
    public OrderPayment? Payment { get; set; }
    public OrderBilling? Billing { get; set; }
    public DateTimeOffset? PlacedAt { get; set; }
}

/// <summary>Body of <c>PUT /orders/{id}</c>. Properties left null are not sent.</summary>
public sealed class OrderUpdateRequest
{
    public Customer? Customer { get; set; }
    public List<OrderItem>? Items { get; set; }
    public string? Note { get; set; }
    public string? Currency { get; set; }
    public decimal? Price { get; set; }
}

public sealed class Order
{
    public string? Id { get; set; }
    public string? UserId { get; set; }
    public string? Status { get; set; }
    public SalesChannel? SalesChannel { get; set; }
    public Customer? Customer { get; set; }
    public List<OrderItem>? Items { get; set; }
    public string? Note { get; set; }
    public string? Language { get; set; }
    public string? Currency { get; set; }
    public decimal? Price { get; set; }
    public OrderPayment? Payment { get; set; }
    public OrderBilling? Billing { get; set; }
    public DateTimeOffset? PlacedAt { get; set; }

    /// <summary>Shipments of this order. The docs leave their shape open, so they are kept as raw JSON.</summary>
    public List<JsonElement>? Shipments { get; set; }

    /// <summary>Activity log, as raw JSON.</summary>
    public List<JsonElement>? Activities { get; set; }
    public DateTimeOffset? CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}
