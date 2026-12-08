using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Shipink;

/// <summary>Orders. An order must exist before a shipment can be created for it.</summary>
public sealed class OrdersResource
{
    private const string Path = "/orders";
    private readonly ShipinkHttp _http;
    internal OrdersResource(ShipinkHttp http) => _http = http;

    /// <summary>One page of orders.</summary>
    public Task<PagedList<Order>> ListAsync(int page = 1, int limit = 10, CancellationToken cancellationToken = default) =>
        _http.PageAsync<Order>(Path, page, limit, null, cancellationToken);

    /// <summary>Every order, fetched page by page as you iterate.</summary>
    public IAsyncEnumerable<Order> ListAllAsync(int pageSize = 100, CancellationToken cancellationToken = default) =>
        _http.AllAsync<Order>(Path, pageSize, null, cancellationToken);

    public Task<Order> GetAsync(string orderId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Order>(Path + "/" + ShipinkHttp.Id(orderId, nameof(orderId)), cancellationToken);

    public Task<Order> CreateAsync(OrderCreateRequest request, CancellationToken cancellationToken = default) =>
        _http.SendAsync<OrderCreateRequest, Order>(HttpMethod.Post, Path, request, cancellationToken);

    public Task<Order> UpdateAsync(string orderId, OrderUpdateRequest request, CancellationToken cancellationToken = default) =>
        _http.SendAsync<OrderUpdateRequest, Order>(HttpMethod.Put, Path + "/" + ShipinkHttp.Id(orderId, nameof(orderId)), request, cancellationToken);

    public Task DeleteAsync(string orderId, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync(Path + "/" + ShipinkHttp.Id(orderId, nameof(orderId)), cancellationToken);
}

/// <summary>Shipments and their labels.</summary>
public sealed class ShipmentsResource
{
    private const string Path = "/shipments";
    private readonly ShipinkHttp _http;
    internal ShipmentsResource(ShipinkHttp http) => _http = http;

    /// <summary>One page of shipments.</summary>
    public Task<PagedList<Shipment>> ListAsync(int page = 1, int limit = 10, CancellationToken cancellationToken = default) =>
        _http.PageAsync<Shipment>(Path, page, limit, null, cancellationToken);

    /// <summary>Every shipment, fetched page by page as you iterate.</summary>
    public IAsyncEnumerable<Shipment> ListAllAsync(int pageSize = 100, CancellationToken cancellationToken = default) =>
        _http.AllAsync<Shipment>(Path, pageSize, null, cancellationToken);

    public Task<Shipment> GetAsync(string shipmentId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Shipment>(Path + "/" + ShipinkHttp.Id(shipmentId, nameof(shipmentId)), cancellationToken);

    /// <summary>
    /// Creates a shipment and its label. This call waits for the carrier and can take up to 45 seconds.
    /// </summary>
    /// <remarks>
    /// It is not idempotent. It is repeated automatically only when the API says no shipment was created
    /// (<see cref="ShipinkException.IsRetryable"/>). If it ends in a <see cref="TimeoutException"/> or a network
    /// error, the shipment may exist: look for your order in <see cref="ListAsync"/> before sending it again,
    /// or you may buy a second label.
    /// </remarks>
    /// <param name="request">The shipment to create.</param>
    /// <param name="labelLanguage">Language of the label: <c>tr</c> or <c>en</c>.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<Shipment> CreateAsync(ShipmentCreateRequest request, string? labelLanguage = null,
        CancellationToken cancellationToken = default) =>
        _http.SendAsync<ShipmentCreateRequest, Shipment>(HttpMethod.Post, Path, request, cancellationToken,
            _http.Options.ShipmentTimeout, labelLanguage);

    /// <summary>
    /// Cancels a shipment. Only pending or cancelled shipments can be deleted; one that was handed to the
    /// carrier or delivered returns <see cref="ShipinkErrorCodes.InvalidInput"/>.
    /// </summary>
    public Task DeleteAsync(string shipmentId, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync(Path + "/" + ShipinkHttp.Id(shipmentId, nameof(shipmentId)), cancellationToken);
}

/// <summary>Shipping prices.</summary>
public sealed class RatesResource
{
    private readonly ShipinkHttp _http;
    internal RatesResource(ShipinkHttp http) => _http = http;

    /// <summary>
    /// Prices from the carriers available for these packages and this recipient. Prices exclude VAT,
    /// and a price of 0 means "no price for this route" (<see cref="Rate.HasPrice"/>).
    /// </summary>
    public async Task<IReadOnlyList<Rate>> CalculateAsync(RateRequest request, CancellationToken cancellationToken = default) =>
        await _http.SendAsync<RateRequest, List<Rate>>(HttpMethod.Post, "/rates", request, cancellationToken).ConfigureAwait(false);
}

/// <summary>Delivery status.</summary>
public sealed class TrackingsResource
{
    private readonly ShipinkHttp _http;
    internal TrackingsResource(ShipinkHttp http) => _http = http;

    public Task<Tracking> GetAsync(string trackingNumber, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Tracking>("/trackings/" + ShipinkHttp.Id(trackingNumber, nameof(trackingNumber)), cancellationToken);
}

/// <summary>Saved customer and recipient addresses.</summary>
public sealed class AddressBookResource
{
    private const string Path = "/addresses";
    private readonly ShipinkHttp _http;
    internal AddressBookResource(ShipinkHttp http) => _http = http;

    /// <summary>One page of address book entries.</summary>
    public Task<PagedList<AddressBookEntry>> ListAsync(int page = 1, int limit = 10, AddressBookFilter? filter = null,
        CancellationToken cancellationToken = default) =>
        _http.PageAsync<AddressBookEntry>(Path, page, limit, Query(filter), cancellationToken);

    /// <summary>Every entry, fetched page by page as you iterate.</summary>
    public IAsyncEnumerable<AddressBookEntry> ListAllAsync(AddressBookFilter? filter = null, int pageSize = 100,
        CancellationToken cancellationToken = default) =>
        _http.AllAsync<AddressBookEntry>(Path, pageSize, Query(filter), cancellationToken);

    public Task<AddressBookEntry> GetAsync(string id, CancellationToken cancellationToken = default) =>
        _http.GetAsync<AddressBookEntry>(Path + "/" + ShipinkHttp.Id(id, nameof(id)), cancellationToken);

    public Task<AddressBookEntry> CreateAsync(AddressBookRequest request, CancellationToken cancellationToken = default) =>
        _http.SendAsync<AddressBookRequest, AddressBookEntry>(HttpMethod.Post, Path, request, cancellationToken);

    /// <summary>Only the properties you set are changed.</summary>
    public Task<AddressBookEntry> UpdateAsync(string id, AddressBookRequest request, CancellationToken cancellationToken = default) =>
        _http.SendAsync<AddressBookRequest, AddressBookEntry>(HttpMethod.Put, Path + "/" + ShipinkHttp.Id(id, nameof(id)), request, cancellationToken);

    public Task DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync(Path + "/" + ShipinkHttp.Id(id, nameof(id)), cancellationToken);

    private static string? Query(AddressBookFilter? f)
    {
        if (f is null) return null;
        string? query = null;
        if (!string.IsNullOrEmpty(f.Name)) query += "&name=" + Uri.EscapeDataString(f.Name!);
        if (!string.IsNullOrEmpty(f.Phone)) query += "&phone=" + Uri.EscapeDataString(f.Phone!);
        if (!string.IsNullOrEmpty(f.Email)) query += "&email=" + Uri.EscapeDataString(f.Email!);
        return query;
    }
}

/// <summary>Warehouses: the addresses you ship from.</summary>
public sealed class WarehousesResource
{
    private const string Path = "/warehouses";
    private readonly ShipinkHttp _http;
    internal WarehousesResource(ShipinkHttp http) => _http = http;

    /// <summary>One page of warehouses.</summary>
    public Task<PagedList<Warehouse>> ListAsync(int page = 1, int limit = 10, CancellationToken cancellationToken = default) =>
        _http.PageAsync<Warehouse>(Path, page, limit, null, cancellationToken);

    /// <summary>Every warehouse, fetched page by page as you iterate.</summary>
    public IAsyncEnumerable<Warehouse> ListAllAsync(int pageSize = 100, CancellationToken cancellationToken = default) =>
        _http.AllAsync<Warehouse>(Path, pageSize, null, cancellationToken);

    public Task<Warehouse> GetAsync(string warehouseId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Warehouse>(Path + "/" + ShipinkHttp.Id(warehouseId, nameof(warehouseId)), cancellationToken);

    public Task<Warehouse> CreateAsync(WarehouseRequest request, CancellationToken cancellationToken = default) =>
        _http.SendAsync<WarehouseRequest, Warehouse>(HttpMethod.Post, Path, request, cancellationToken);

    public Task<Warehouse> UpdateAsync(string warehouseId, WarehouseRequest request, CancellationToken cancellationToken = default) =>
        _http.SendAsync<WarehouseRequest, Warehouse>(HttpMethod.Put, Path + "/" + ShipinkHttp.Id(warehouseId, nameof(warehouseId)), request, cancellationToken);

    public Task DeleteAsync(string warehouseId, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync(Path + "/" + ShipinkHttp.Id(warehouseId, nameof(warehouseId)), cancellationToken);
}

/// <summary>Carriers available in Shipink.</summary>
public sealed class CarriersResource
{
    private readonly ShipinkHttp _http;
    internal CarriersResource(ShipinkHttp http) => _http = http;

    public Task<IReadOnlyList<Carrier>> ListAsync(CancellationToken cancellationToken = default) =>
        _http.ListAsync<Carrier>("/carriers", cancellationToken);
}

/// <summary>Services the carriers offer.</summary>
public sealed class CarrierServicesResource
{
    private readonly ShipinkHttp _http;
    internal CarrierServicesResource(ShipinkHttp http) => _http = http;

    /// <param name="carrierId">Only this carrier's services, e.g. <c>sendeo</c>.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public Task<IReadOnlyList<CarrierService>> ListAsync(string? carrierId = null, CancellationToken cancellationToken = default) =>
        _http.ListAsync<CarrierService>(
            string.IsNullOrEmpty(carrierId) ? "/carrier-services" : "/carrier-services?carrier_id=" + Uri.EscapeDataString(carrierId!),
            cancellationToken);
}

/// <summary>Carrier accounts linked to your Shipink account.</summary>
public sealed class CarrierAccountsResource
{
    private const string Path = "/carrier-accounts";
    private readonly ShipinkHttp _http;
    internal CarrierAccountsResource(ShipinkHttp http) => _http = http;

    /// <summary>One page of carrier accounts.</summary>
    public Task<PagedList<CarrierAccount>> ListAsync(int page = 1, int limit = 10, CancellationToken cancellationToken = default) =>
        _http.PageAsync<CarrierAccount>(Path, page, limit, null, cancellationToken);

    /// <summary>Every carrier account, fetched page by page as you iterate.</summary>
    public IAsyncEnumerable<CarrierAccount> ListAllAsync(int pageSize = 100, CancellationToken cancellationToken = default) =>
        _http.AllAsync<CarrierAccount>(Path, pageSize, null, cancellationToken);
}

/// <summary>Payment cards. A card id is needed to create shipments on Shipink agreements.</summary>
public sealed class CardsResource
{
    private const string Path = "/cards";
    private readonly ShipinkHttp _http;
    internal CardsResource(ShipinkHttp http) => _http = http;

    /// <summary>One page of cards.</summary>
    public Task<PagedList<Card>> ListAsync(int page = 1, int limit = 10, CancellationToken cancellationToken = default) =>
        _http.PageAsync<Card>(Path, page, limit, null, cancellationToken);

    /// <summary>Every card, fetched page by page as you iterate.</summary>
    public IAsyncEnumerable<Card> ListAllAsync(int pageSize = 100, CancellationToken cancellationToken = default) =>
        _http.AllAsync<Card>(Path, pageSize, null, cancellationToken);
}
