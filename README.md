# Shipink .NET SDK

.NET client for the [Shipink API](https://docs.shipink.io/api): orders, rates, shipments and labels, tracking, warehouses and carriers.

- Targets `net8.0` and `netstandard2.0` (.NET Framework 4.6.2+, .NET Core, Mono, Unity).
- Signs in for you, keeps the token and renews it before it expires.
- Typed requests, responses and errors.
- No reflection: JSON is source-generated, so the library is safe to trim and to compile ahead of time.

## Install

```
dotnet add package Shipink
```

## Quick start

Build against the **test** environment first ([sign up](https://app.dev.shipink.io/signup)). Real cards do not work there; use the test cards from the docs.

```csharp
using Shipink;

var shipink = new ShipinkClient(new ShipinkOptions
{
    Username = Environment.GetEnvironmentVariable("SHIPINK_USERNAME"),
    Password = Environment.GetEnvironmentVariable("SHIPINK_PASSWORD"),
    Environment = ShipinkEnvironment.Test,
});

// 1. The warehouse you ship from
var warehouse = (await shipink.Warehouses.ListAsync()).Items[0];

// 2. The order
var order = await shipink.Orders.CreateAsync(new OrderCreateRequest
{
    Customer = new Customer
    {
        Name = "Ali Yılmaz",
        Phone = new Phone { Main = "905321234567" },
        Email = new Email { Main = "ali@example.com" },
        Address = new Address
        {
            Street = "Örnek Sokak No:1", City = "Maltepe", State = "İstanbul",
            Zip = "34857", CountryCode = "TR",
        },
    },
    Items = { new OrderItem { Name = "T-Shirt", Quantity = 2, Price = 299.90m } },
    Currency = "TRY",
    Price = 599.80m,
});

// 3. Prices
var package = new Package { Weight = 1, Length = 20, Width = 15, Height = 10 }; // kg and cm by default
var rates = await shipink.Rates.CalculateAsync(new RateRequest(
    warehouse.Id!,
    new RateRecipient { City = "Maltepe", State = "İstanbul", Zip = "34857", CountryCode = "TR" },
    package));

var rate = rates.Where(r => r.HasPrice).OrderBy(r => r.CarrierService!.Price).First();

// 4. The shipment and its label
string? cardId = null;
if (rate.RequiresCard) // Shipink agreement: paid from your balance / card
{
    var cards = await shipink.Cards.ListAsync();
    cardId = cards.Items.First(c => c.Default == true).Id;
}

var shipment = await shipink.Shipments.CreateAsync(new ShipmentCreateRequest
{
    OrderId = order.Id,
    CarrierServiceId = rate.CarrierService!.Id,
    CarrierAccountId = rate.CarrierAccountId,
    WarehouseId = warehouse.Id,
    CardId = cardId,
    Packages = { package },
}, labelLanguage: "tr");

var labelPdf = shipment.Document?.Labels?.FirstOrDefault()?.Pdf;

// 5. Tracking
var tracking = await shipink.Trackings.GetAsync(shipment.Tracking!.Id!);
Console.WriteLine(tracking.Status?.Code); // pending, in-transit, delivered ...
```

Create **one** `ShipinkClient` and share it. It is thread-safe, and sharing it reuses the token and the connections.

## ASP.NET Core

```csharp
builder.Services.AddShipink(o =>
{
    o.Username = builder.Configuration["Shipink:Username"];
    o.Password = builder.Configuration["Shipink:Password"];
    o.Environment = ShipinkEnvironment.Test;
});
```

Then take `ShipinkClient` in a constructor. `AddShipink` returns the `IHttpClientBuilder`, so you can add your own handlers (logging, resilience).

## What is covered

| Property | Calls |
|---|---|
| `Orders` | `ListAsync`, `ListAllAsync`, `GetAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync` |
| `Shipments` | `ListAsync`, `ListAllAsync`, `GetAsync`, `CreateAsync`, `DeleteAsync` (cancel) |
| `Rates` | `CalculateAsync` |
| `Trackings` | `GetAsync` |
| `Addresses` | `ListAsync`, `ListAllAsync`, `GetAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync` |
| `Warehouses` | `ListAsync`, `ListAllAsync`, `GetAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync` |
| `Carriers`, `CarrierServices` | `ListAsync` |
| `CarrierAccounts`, `Cards` | `ListAsync`, `ListAllAsync` |

Every call takes an optional `CancellationToken`.

## Lists

`ListAsync(page, limit)` returns one page (`Items`, `Total`, `HasMore`); `limit` is at most 100. `ListAllAsync` fetches the pages as you iterate:

```csharp
await foreach (var order in shipink.Orders.ListAllAsync())
{
    // ...
}
```

## Errors

A failed call throws `ShipinkException`:

```csharp
try
{
    await shipink.Shipments.CreateAsync(request);
}
catch (ShipinkException ex) when (ex.Code == ShipinkErrorCodes.InvalidInput)
{
    foreach (var d in ex.Details) Console.WriteLine($"{d.Field}: {d.Error}");
    Console.WriteLine(ex.CarrierError); // the carrier's own message, when there is one
}
```

- Branch on `Code` (`ShipinkErrorCodes`), not on `Message`: the message is localized.
- `StatusCode` is the HTTP status, `Details` the field errors, `ResponseBody` the start of the raw answer.
- A wrong username or password throws `ShipinkAuthenticationException`.

## Creating shipments safely

`Shipments.CreateAsync` waits for the carrier (up to 45 seconds) and is **not idempotent**.

- The SDK repeats it only when the API answers `CARRIER_UNAVAILABLE` or `SHIPMENT_CARRIER_REQUEST_TIMEOUT`. In those cases no shipment was created and any charge was reverted.
- If it ends in a `TimeoutException` or a network error, the shipment **may exist**. Look for your order in `Shipments.ListAsync()` before you send it again, or you may buy a second label.
- Cash on delivery: set `Payment = new ShipmentPayment { Type = PaymentTypes.CodCash, Amount = ..., Currency = "TRY" }`. Pass `PaymentType = new List<string> { PaymentTypes.CodCash }` to `Rates.CalculateAsync` to list only the services that support it.
- Returns: `Direction = ShipmentDirections.Incoming`.

## Good to know

- Prices exclude VAT. On Shipink agreements `CarrierService.Charge` (or `ChargeTry`) is what is debited from your balance.
- A rate price of `0` means "no price for this route", not free. Check `Rate.HasPrice`.
- `DeliveryTime` is in hours.
- A label link returns 404 until `ShipmentLabel.IsReady`.

## Options

| Option | Default | |
|---|---|---|
| `Environment` | `Production` | `Test` is `https://api.dev.shipink.io` |
| `BaseUrl` | – | Overrides `Environment` |
| `Timeout` | 30 s | Per request |
| `ShipmentTimeout` | 60 s | For `Shipments.CreateAsync`; keep it above 45 s |
| `MaxRetries` | 2 | Reads on network / gateway errors, and anything the API marks retryable. `0` turns it off |

## Development

```
dotnet test
```

The tests run against a fake HTTP handler, on .NET 8 and on .NET Framework 4.8 (which exercises the `netstandard2.0` build). They make no network calls.

## License

[MIT](LICENSE)
