using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Shipink.Tests;

public class ShipinkClientTests
{
    private const string OneOrder = """{"success":true,"meta":{"status":200,"message":"ok"},"data":{"id":"fF3jGNEosBXM","status":"created","price":1500.50,"currency":"TRY"}}""";

    private static (ShipinkClient Client, FakeApi Api, TestClock Clock, List<TimeSpan> Delays) Create(
        Func<Call, HttpResponseMessage> api, Action<ShipinkOptions>? configure = null)
    {
        var fake = new FakeApi(api);
        var clock = new TestClock();
        var delays = new List<TimeSpan>();
        var options = new ShipinkOptions
        {
            Username = "user@example.com",
            Password = "secret",
            Environment = ShipinkEnvironment.Test,
            Clock = () => clock.Now,
            Delay = (d, _) => { delays.Add(d); return Task.CompletedTask; },
        };
        configure?.Invoke(options);
        return (new ShipinkClient(new HttpClient(fake), options), fake, clock, delays);
    }

    // ─── Token ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Logs_in_once_and_sends_the_token()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, OneOrder));

        await client.Orders.GetAsync("a");
        await client.Orders.GetAsync("b");

        var login = Assert.Single(api.TokenCalls);
        using var body = JsonDocument.Parse(login.Body!);
        Assert.Equal("user@example.com", body.RootElement.GetProperty("username").GetString());
        Assert.Equal("secret", body.RootElement.GetProperty("password").GetString());
        Assert.False(body.RootElement.TryGetProperty("refresh_token", out _));
        Assert.All(api.ApiCalls, c => Assert.Equal("access-1", c.Token));
    }

    [Fact]
    public async Task Concurrent_calls_share_one_login()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, OneOrder));
        api.Latency = TimeSpan.FromMilliseconds(30);

        await Task.WhenAll(Enumerable.Range(0, 25).Select(i => client.Orders.GetAsync("o" + i)));

        Assert.Single(api.TokenCalls);
        Assert.Equal(25, api.ApiCalls.Count);
    }

    [Fact]
    public async Task Renews_with_the_refresh_token_before_expiry()
    {
        var (client, api, clock, _) = Create(_ => FakeApi.Json(200, OneOrder));

        await client.Orders.GetAsync("a");
        clock.Now = clock.Now.AddSeconds(3600 - 30); // inside the one-minute safety margin
        await client.Orders.GetAsync("b");

        Assert.Equal(2, api.TokenCalls.Count);
        Assert.Contains("\"refresh_token\":\"refresh-1\"", api.TokenCalls[1].Body);
        Assert.DoesNotContain("password", api.TokenCalls[1].Body);
        Assert.Equal("access-2", api.ApiCalls[1].Token);
    }

    [Fact]
    public async Task Logs_in_again_when_the_refresh_token_has_expired()
    {
        var (client, api, clock, _) = Create(_ => FakeApi.Json(200, OneOrder));
        api.Token = c => c.Body!.Contains("refresh_token")
            ? FakeApi.Json(401, """{"error":"invalid_grant","error_description":"Token is not active"}""")
            : null;

        await client.Orders.GetAsync("a");
        clock.Now = clock.Now.AddHours(2);
        await client.Orders.GetAsync("b");

        Assert.Equal(3, api.TokenCalls.Count); // login, failed refresh, login
        Assert.Contains("password", api.TokenCalls[2].Body);
    }

    [Fact]
    public async Task A_rejected_token_is_renewed_and_the_request_sent_once_more()
    {
        var (client, api, _, _) = Create(c => c.Token == "access-1" ? FakeApi.Empty(401) : FakeApi.Json(200, OneOrder));

        var order = await client.Orders.GetAsync("a");

        Assert.Equal("fF3jGNEosBXM", order.Id);
        Assert.Equal(new[] { "access-1", "access-2" }, api.ApiCalls.Select(c => c.Token));
    }

    [Fact]
    public async Task A_second_401_is_reported()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Empty(401));

        var ex = await Assert.ThrowsAsync<ShipinkException>(() => client.Orders.GetAsync("a"));

        Assert.Equal(401, ex.StatusCode);
        Assert.Equal(2, api.ApiCalls.Count);
    }

    [Fact]
    public async Task Wrong_credentials_throw_an_authentication_error()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, OneOrder));
        api.Token = _ => FakeApi.Json(401, """{"error":"invalid_grant","error_description":"Invalid user credentials"}""");

        var ex = await Assert.ThrowsAsync<ShipinkAuthenticationException>(() => client.Orders.GetAsync("a"));

        Assert.Equal(401, ex.StatusCode);
        Assert.Equal("invalid_grant", ex.Code);
        Assert.Equal("Invalid user credentials", ex.Message);
        Assert.Empty(api.ApiCalls);
    }

    [Fact]
    public async Task A_login_service_that_is_down_is_not_an_authentication_error()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, OneOrder));
        api.Token = _ => FakeApi.Json(503, """{"message":"upstream is down"}""");

        var ex = await Assert.ThrowsAsync<ShipinkException>(() => client.Orders.GetAsync("a"));

        Assert.Equal(503, ex.StatusCode);
        Assert.Equal("upstream is down", ex.Message);
    }

    [Fact]
    public async Task A_failing_refresh_is_not_mistaken_for_an_expired_one()
    {
        var (client, api, clock, _) = Create(_ => FakeApi.Json(200, OneOrder));
        await client.Orders.GetAsync("a");

        api.Token = _ => FakeApi.Empty(502);
        clock.Now = clock.Now.AddHours(2);
        var ex = await Assert.ThrowsAsync<ShipinkException>(() => client.Orders.GetAsync("b"));
        Assert.Equal(502, ex.StatusCode);
        Assert.Equal(2, api.TokenCalls.Count); // login, failed refresh; no second login

        // The refresh token is still good once the service is back.
        api.Token = null;
        await client.Orders.GetAsync("c");
        Assert.Contains("refresh-1", api.TokenCalls[2].Body);
    }

    [Fact]
    public async Task A_rejected_refresh_token_is_not_offered_again()
    {
        var (client, api, clock, _) = Create(_ => FakeApi.Json(200, OneOrder));
        await client.Orders.GetAsync("a");

        api.Token = _ => FakeApi.Json(401, """{"error":"invalid_grant"}""");
        clock.Now = clock.Now.AddHours(2);
        await Assert.ThrowsAsync<ShipinkAuthenticationException>(() => client.Orders.GetAsync("b"));
        await Assert.ThrowsAsync<ShipinkAuthenticationException>(() => client.Orders.GetAsync("c"));

        Assert.Equal(4, api.TokenCalls.Count); // login; refresh + login; login only
        Assert.Contains("password", api.TokenCalls[3].Body);
    }

    // ─── Responses ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Rates_without_data_are_an_empty_list()
    {
        var (client, _, _, _) = Create(_ => FakeApi.Json(200, """{"success":true,"meta":{"message":"ok"},"data":null}"""));

        Assert.Empty(await client.Rates.CalculateAsync(new RateRequest()));
    }

    [Fact]
    public async Task A_date_in_an_unexpected_shape_does_not_break_the_rest_of_the_answer()
    {
        var (client, _, _, _) = Create(_ => FakeApi.Json(200,
            """{"success":true,"data":{"id":"o1","placed_at":{"seconds":1},"created_at":[1,2],"currency":"TRY"}}"""));

        var order = await client.Orders.GetAsync("o1");

        Assert.Null(order.PlacedAt);
        Assert.Null(order.CreatedAt);
        Assert.Equal("TRY", order.Currency);
    }

    [Fact]
    public async Task Reads_a_wrapped_list_and_its_total()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, """
            {"success":true,"meta":{"status":200,"message":"orders successfully received","total":42},
             "data":[{"id":"fF3jGNEosBXM",
                      "customer":{"name":"Ali Yılmaz","email":{"main":"ali@example.com","work":""},
                                  "address":{"street":"Örnek Sokak No:1","city":"Maltepe","state":"İstanbul","zip":"34857","country_code":"TR"}},
                      "items":[{"name":"T-Shirt","quantity":2,"price":299.90}],
                      "currency":"TRY","price":599.80,"payment":{"method":"credit-card","status":"completed"},
                      "status":"shipped","created_at":"2026-03-01T10:00:00Z","deleted_at":"0001-01-01T00:00:00Z","updated_at":""}]}
            """));

        var page = await client.Orders.ListAsync(page: 2, limit: 1);

        Assert.Equal("/orders?page=2&limit=1", api.ApiCalls[0].Path);
        Assert.Equal(42, page.Total);
        Assert.True(page.HasMore);
        var order = Assert.Single(page.Items);
        Assert.Equal("İstanbul", order.Customer!.Address!.State);
        Assert.Equal("TR", order.Customer.Address.CountryCode);
        Assert.Equal(299.90m, order.Items![0].Price);
        Assert.Equal(OrderPaymentMethods.CreditCard, order.Payment!.Method);
        Assert.Equal(new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.Zero), order.CreatedAt);
        Assert.Null(order.DeletedAt); // year 1 means "no date"
        Assert.Null(order.UpdatedAt); // an empty date does not break the response
    }

    [Fact]
    public async Task Reads_an_unwrapped_object_as_the_docs_show_it()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, """
            {"id":"track_abc123","direction":"outgoing",
             "carrier":{"shipment_id":"507855220681824288","tracking_url":"https://kargo.aras.com.tr/track/507855220681824288"},
             "status":{"code":"in-transit","message":"Kargo transfer merkezinde","location":"Ankara","date":"2024-03-16T08:30:00Z"},
             "history":[{"code":"pending","message":"","location":"","date":"2024-03-15T10:00:00Z"},
                        {"code":"in-transit","message":"Kargo transfer merkezinde","location":"Ankara","date":"2024-03-16T08:30:00Z"}]}
            """));

        var tracking = await client.Trackings.GetAsync("507855220681824288");

        Assert.Equal("/trackings/507855220681824288", api.ApiCalls[0].Path);
        Assert.Equal(TrackingStatusCodes.InTransit, tracking.Status!.Code);
        Assert.Equal("Ankara", tracking.Status.Location);
        Assert.Equal(2, tracking.History!.Count);
        Assert.Equal("507855220681824288", tracking.Carrier!.ShipmentId);
    }

    [Fact]
    public async Task Reads_rates_with_their_helpers()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, """
            {"data":[{"id":"0-hepsijet_standart","carrier_id":"hepsijet","carrier_account_id":"4a2e",
                      "carrier_service":{"id":"hepsijet_standart","price":29.90,"currency":"TRY","delivery_time":48,"provider":"shipink","charge":35.88},
                      "cheapest":true,"carrier_degraded":true},
                     {"id":"1-yurtici_standart","carrier_service":{"id":"yurtici_standart","price":0,"provider":"user"}}]}
            """));

        var rates = await client.Rates.CalculateAsync(new RateRequest(
            "96bfcda0", new RateRecipient { City = "Serdivan", State = "Sakarya", CountryCode = "TR" },
            new Package { Weight = 10, Length = 10, Width = 1, Height = 10 })
        {
            PaymentType = new List<string> { PaymentTypes.CodCash },
        });

        using var sent = JsonDocument.Parse(api.ApiCalls[0].Body!);
        Assert.Equal("96bfcda0", sent.RootElement.GetProperty("warehouse_id").GetString());
        Assert.Equal("Serdivan", sent.RootElement.GetProperty("recipient")[0].GetProperty("city").GetString());
        Assert.Equal("CODCash", sent.RootElement.GetProperty("payment_type")[0].GetString());
        Assert.Equal("kg", sent.RootElement.GetProperty("packages")[0].GetProperty("weight_unit").GetString());

        Assert.Equal(2, rates.Count);
        Assert.True(rates[0].HasPrice);
        Assert.True(rates[0].RequiresCard);
        Assert.True(rates[0].CarrierDegraded);
        Assert.Equal(35.88m, rates[0].CarrierService!.Charge);
        Assert.False(rates[1].HasPrice); // 0 = no price for this route
        Assert.False(rates[1].RequiresCard);
    }

    [Fact]
    public async Task Delete_accepts_a_message_only_answer()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, """{"success":true,"meta":{"status":200,"message":"deleted"}}"""));

        await client.Warehouses.DeleteAsync("96bfcda0-444f");

        Assert.Equal("DELETE", api.ApiCalls[0].Method);
        Assert.Equal("/warehouses/96bfcda0-444f", api.ApiCalls[0].Path);
    }

    [Fact]
    public async Task List_all_walks_the_pages()
    {
        var (client, api, _, _) = Create(c =>
        {
            var page = int.Parse(c.Path.Split(new[] { "page=" }, StringSplitOptions.None)[1].Split('&')[0]);
            var ids = page switch { 1 => new[] { "a", "b" }, 2 => new[] { "c", "d" }, _ => new[] { "e" } };
            var data = string.Join(",", ids.Select(i => $$"""{"id":"{{i}}"}"""));
            return FakeApi.Json(200, $$"""{"success":true,"meta":{"total":5},"data":[{{data}}]}""");
        });

        var seen = new List<string?>();
        await foreach (var card in client.Cards.ListAllAsync(pageSize: 2)) seen.Add(card.Id);

        Assert.Equal(new[] { "a", "b", "c", "d", "e" }, seen);
        Assert.Equal(3, api.ApiCalls.Count);
    }

    [Fact]
    public async Task Address_filters_are_escaped()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, """{"success":true,"data":[]}"""));

        var page = await client.Addresses.ListAsync(filter: new AddressBookFilter { Name = "Ali Yılmaz", Phone = "+90555" });

        Assert.Empty(page.Items);
        Assert.False(page.HasMore);
        Assert.Equal("/addresses?page=1&limit=10&name=Ali%20Y%C4%B1lmaz&phone=%2B90555", api.ApiCalls[0].Path);
    }

    // ─── Errors ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task An_error_answer_becomes_an_exception_with_code_and_details()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(400, """
            {"success":false,"meta":{"status":400,"code":"INVALID_INPUT","message":"There is some problem with the data you submitted.",
             "details":[{"field":"name","error":"cannot be blank"},{"field":"carrier_error","error":"Alıcı telefonu hatalı"}]}}
            """));

        var ex = await Assert.ThrowsAsync<ShipinkException>(() => client.Orders.CreateAsync(new OrderCreateRequest()));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(ShipinkErrorCodes.InvalidInput, ex.Code);
        Assert.Equal("There is some problem with the data you submitted.", ex.Message);
        Assert.Equal(2, ex.Details.Count);
        Assert.Equal("name", ex.Details[0].Field);
        Assert.Equal("Alıcı telefonu hatalı", ex.CarrierError);
        Assert.False(ex.IsRetryable);
        Assert.Single(api.ApiCalls);
    }

    [Fact]
    public async Task Success_false_with_http_200_is_an_error()
    {
        var (client, _, _, _) = Create(_ => FakeApi.Json(200, """{"success":false,"meta":{"code":"NOT_FOUND","message":"not found"}}"""));

        var ex = await Assert.ThrowsAsync<ShipinkException>(() => client.Shipments.GetAsync("x"));

        Assert.Equal(ShipinkErrorCodes.NotFound, ex.Code);
    }

    [Fact]
    public async Task A_gateway_page_that_is_not_json_is_still_an_error_with_the_status()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(502, "<html>Bad Gateway</html>"), o => o.MaxRetries = 0);

        var ex = await Assert.ThrowsAsync<ShipinkException>(() => client.Carriers.ListAsync());

        Assert.Equal(502, ex.StatusCode);
        Assert.Null(ex.Code);
        Assert.Contains("Bad Gateway", ex.ResponseBody);
        Assert.Single(api.ApiCalls);
    }

    // ─── Shipments and retries ──────────────────────────────────────────────

    private static ShipmentCreateRequest NewShipment() => new()
    {
        OrderId = "Nc220IyHvpV_",
        CarrierServiceId = "aras_standart",
        CarrierAccountId = "efd4158f",
        WarehouseId = "b4213a03",
        Packages = { new Package { Weight = 1, Length = 20, Width = 15, Height = 10 } },
        Payment = new ShipmentPayment { Type = PaymentTypes.CodCash, Amount = 599.80m, Currency = "TRY" },
        Incoterm = Incoterms.Dap,
    };

    private const string OneShipment = """
        {"success":true,"meta":{"status":200},"data":{"id":"17ebb574","order_id":"Nc220IyHvpV_",
         "carrier":{"shipment_id":"507855220681824288","carrier_id":"aras"},
         "document":{"labels":[{"process":"ready","pdf":"https://access.shipink.io/document/label.pdf"}],"etgb_form":{"url":"https://x/etgb.pdf"}},
         "tracking":{"id":"SP123","status":"pending"},"customs":{"incoterm":"DAP","reason":"sale"},"rate":{"estimated_price":45.00}}}
        """;

    [Fact]
    public async Task Create_shipment_sends_the_documented_body_and_label_language()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, OneShipment));

        var shipment = await client.Shipments.CreateAsync(NewShipment(), labelLanguage: "en");

        var call = Assert.Single(api.ApiCalls);
        Assert.Equal("POST", call.Method);
        Assert.Equal("/shipments", call.Path);
        Assert.Equal("en", call.Language);
        using var sent = JsonDocument.Parse(call.Body!);
        var root = sent.RootElement;
        Assert.Equal("Nc220IyHvpV_", root.GetProperty("order_id").GetString());
        Assert.Equal("aras_standart", root.GetProperty("carrier_service_id").GetString());
        Assert.Equal("CODCash", root.GetProperty("payment").GetProperty("type").GetString());
        Assert.Equal(599.80m, root.GetProperty("payment").GetProperty("amount").GetDecimal());
        Assert.Equal("DAP", root.GetProperty("incoterm").GetString());
        Assert.Equal("cm", root.GetProperty("packages")[0].GetProperty("dimension_unit").GetString());
        Assert.False(root.TryGetProperty("card_id", out _));   // unset values are left out
        Assert.False(root.TryGetProperty("direction", out _));

        Assert.Equal("17ebb574", shipment.Id);
        Assert.True(shipment.Document!.Labels![0].IsReady);
        Assert.Equal("https://x/etgb.pdf", shipment.Document.EtgbForm!.Url);
        Assert.Equal("DAP", shipment.Customs!.Incoterm);
        Assert.Equal("sale", shipment.Customs.Other!["reason"].GetString());
        Assert.Equal(45.00m, shipment.Rate!.EstimatedPrice);
    }

    [Theory]
    [InlineData(503, "CARRIER_UNAVAILABLE")]
    [InlineData(504, "SHIPMENT_CARRIER_REQUEST_TIMEOUT")]
    public async Task Create_shipment_is_repeated_when_the_api_says_nothing_was_created(int status, string code)
    {
        var n = 0;
        var (client, api, _, delays) = Create(_ => ++n < 3
            ? FakeApi.Json(status, "{\"success\":false,\"meta\":{\"status\":" + status + ",\"code\":\"" + code + "\",\"message\":\"carrier\"}}")
            : FakeApi.Json(200, OneShipment));

        var shipment = await client.Shipments.CreateAsync(NewShipment());

        Assert.Equal("17ebb574", shipment.Id);
        Assert.Equal(3, api.ApiCalls.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) }, delays);
    }

    [Fact]
    public async Task Create_shipment_gives_up_after_the_configured_retries()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(503, """{"success":false,"meta":{"code":"CARRIER_UNAVAILABLE","message":"down"}}"""));

        var ex = await Assert.ThrowsAsync<ShipinkException>(() => client.Shipments.CreateAsync(NewShipment()));

        Assert.True(ex.IsRetryable);
        Assert.Equal(3, api.ApiCalls.Count); // first try + MaxRetries (2)
    }

    [Theory]
    [InlineData(400, """{"success":false,"meta":{"code":"INVALID_INPUT","message":"bad"}}""")]
    [InlineData(502, "<html>Bad Gateway</html>")]
    [InlineData(504, "")] // a gateway timeout without the API's code: the shipment may exist
    public async Task Create_shipment_is_not_repeated_on_other_errors(int status, string body)
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(status, body));

        await Assert.ThrowsAsync<ShipinkException>(() => client.Shipments.CreateAsync(NewShipment()));

        Assert.Single(api.ApiCalls);
    }

    [Fact]
    public async Task Reads_are_repeated_on_gateway_errors()
    {
        var n = 0;
        var (client, api, _, _) = Create(_ => ++n == 1 ? FakeApi.Json(502, "<html/>") : FakeApi.Json(200, OneOrder));

        var order = await client.Orders.GetAsync("a");

        Assert.Equal("fF3jGNEosBXM", order.Id);
        Assert.Equal(2, api.ApiCalls.Count);
    }

    [Fact]
    public async Task Reads_are_repeated_on_network_errors_but_writes_are_not()
    {
        var n = 0;
        var (client, api, _, _) = Create(_ => ++n == 1 ? throw new HttpRequestException("connection reset") : FakeApi.Json(200, OneOrder));

        await client.Orders.GetAsync("a");
        Assert.Equal(2, api.ApiCalls.Count);

        n = 0;
        await Assert.ThrowsAsync<HttpRequestException>(() => client.Orders.CreateAsync(new OrderCreateRequest()));
        Assert.Equal(3, api.ApiCalls.Count);
    }

    [Fact]
    public async Task The_time_limit_ends_in_a_timeout_and_is_not_repeated()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, OneShipment),
            o => o.ShipmentTimeout = TimeSpan.FromMilliseconds(150));
        await client.Orders.GetAsync("warm-up"); // token first, so only the shipment call is slow
        api.Latency = TimeSpan.FromSeconds(5);

        var ex = await Assert.ThrowsAsync<TimeoutException>(() => client.Shipments.CreateAsync(NewShipment()));

        Assert.Contains("may still have been processed", ex.Message);
        Assert.Equal(2, api.ApiCalls.Count);
    }

    [Fact]
    public async Task The_callers_cancellation_is_passed_through()
    {
        var (client, api, _, _) = Create(_ => FakeApi.Json(200, OneOrder));
        await client.Orders.GetAsync("warm-up");
        api.Latency = TimeSpan.FromSeconds(5);
        using var cts = new CancellationTokenSource(100);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.Orders.GetAsync("a", cts.Token));
    }

    // ─── Setup ──────────────────────────────────────────────────────────────

    [Fact]
    public void Missing_credentials_fail_at_construction()
    {
        Assert.Throws<ArgumentException>(() => new ShipinkClient(new ShipinkOptions { Username = "u" }));
    }

    [Fact]
    public async Task Works_from_dependency_injection()
    {
        var fake = new FakeApi(_ => FakeApi.Json(200, OneOrder));
        var services = new ServiceCollection();
        services.AddShipink(o =>
            {
                o.Username = "user@example.com";
                o.Password = "secret";
                o.BaseUrl = new Uri("https://api.dev.shipink.io/");
            })
            .ConfigurePrimaryHttpMessageHandler(() => fake);
        using var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<ShipinkClient>();
        var order = await client.Orders.GetAsync("a");

        Assert.Same(client, provider.GetRequiredService<ShipinkClient>());
        Assert.Equal(1500.50m, order.Price);
        Assert.Equal("/orders/a", fake.ApiCalls[0].Path);
    }
}
