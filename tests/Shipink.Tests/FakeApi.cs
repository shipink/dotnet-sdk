using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Shipink.Tests;

internal sealed class Call(string method, string path, string? token, string? body, string? language)
{
    public string Method { get; } = method;
    public string Path { get; } = path;
    public string? Token { get; } = token;
    public string? Body { get; } = body;
    public string? Language { get; } = language;
}

/// <summary>Stands in for the Shipink API. Answers /token itself and hands everything else to the test.</summary>
internal sealed class FakeApi : HttpMessageHandler
{
    private readonly Func<Call, HttpResponseMessage> _api;
    private readonly List<Call> _calls = new();
    private int _tokens;

    public FakeApi(Func<Call, HttpResponseMessage> api) => _api = api;

    /// <summary>Overrides the built-in /token answer.</summary>
    public Func<Call, HttpResponseMessage?>? Token { get; set; }

    public TimeSpan Latency { get; set; }

    public IReadOnlyList<Call> Calls
    {
        get { lock (_calls) return _calls.ToArray(); }
    }

    public IReadOnlyList<Call> ApiCalls => Where(c => c.Path != "/token");
    public IReadOnlyList<Call> TokenCalls => Where(c => c.Path == "/token");

    private IReadOnlyList<Call> Where(Func<Call, bool> filter)
    {
        var list = new List<Call>();
        foreach (var c in Calls)
            if (filter(c)) list.Add(c);
        return list;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
        var language = request.Headers.TryGetValues("X-Language", out var values) ? string.Join(",", values) : null;
        var call = new Call(request.Method.Method, request.RequestUri!.PathAndQuery, request.Headers.Authorization?.Parameter, body, language);
        lock (_calls) _calls.Add(call);

        if (Latency > TimeSpan.Zero) await Task.Delay(Latency, cancellationToken);

        if (call.Path == "/token")
        {
            var custom = Token?.Invoke(call);
            if (custom is not null) return custom;
            var n = Interlocked.Increment(ref _tokens);
            return Json(200, $$"""{"access_token":"access-{{n}}","refresh_token":"refresh-{{n}}","expires_in":3600,"token_type":"Bearer"}""");
        }

        return _api(call);
    }

    public static HttpResponseMessage Json(int status, string json) =>
        new((HttpStatusCode)status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Empty(int status) => new((HttpStatusCode)status);
}

internal sealed class TestClock
{
    public DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
}
