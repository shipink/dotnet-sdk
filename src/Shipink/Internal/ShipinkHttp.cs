using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Shipink;

/// <summary>Sends requests: token, time limit, retries, and turning responses into data or errors.</summary>
internal sealed class ShipinkHttp
{
    private const string UserAgent = "shipink-dotnet/0.1.0";
    private static readonly MediaTypeWithQualityHeaderValue AcceptJson = new("application/json");

    private readonly Func<HttpClient> _client;
    private readonly ShipinkOptions _options;
    private readonly string _baseUrl;
    private readonly TokenProvider _tokens;

    public ShipinkHttp(Func<HttpClient> client, ShipinkOptions options)
    {
        options.Validate();
        _client = client;
        _options = options;
        _baseUrl = options.ResolveBaseUrl();
        _tokens = new TokenProvider(client, options, _baseUrl);
    }

    public ShipinkOptions Options => _options;

    // ─── What the resources call ────────────────────────────────────────────

    public async Task<T> GetAsync<T>(string path, CancellationToken ct) where T : class
    {
        var result = await SendAsync<T>(HttpMethod.Get, path, null, _options.Timeout, null, ct).ConfigureAwait(false);
        return result.Data ?? throw NoData(path);
    }

    public async Task<T> SendAsync<TBody, T>(HttpMethod method, string path, TBody body, CancellationToken ct,
        TimeSpan? timeout = null, string? language = null) where T : class
    {
        if (body is null) throw new ArgumentNullException(nameof(body));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(body, Json<TBody>.Info);
        var result = await SendAsync<T>(method, path, bytes, timeout ?? _options.Timeout, language, ct).ConfigureAwait(false);
        return result.Data ?? throw NoData(path);
    }

    /// <summary>For calls that send a body and get a list back; no data is an empty list.</summary>
    public async Task<IReadOnlyList<T>> ListAsync<TBody, T>(HttpMethod method, string path, TBody body, CancellationToken ct)
    {
        if (body is null) throw new ArgumentNullException(nameof(body));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(body, Json<TBody>.Info);
        var result = await SendAsync<List<T>>(method, path, bytes, _options.Timeout, null, ct).ConfigureAwait(false);
        return result.Data ?? (IReadOnlyList<T>)Array.Empty<T>();
    }

    public Task DeleteAsync(string path, CancellationToken ct) =>
        SendAsync<object>(HttpMethod.Delete, path, null, _options.Timeout, null, ct);

    public async Task<IReadOnlyList<T>> ListAsync<T>(string path, CancellationToken ct)
    {
        var result = await SendAsync<List<T>>(HttpMethod.Get, path, null, _options.Timeout, null, ct).ConfigureAwait(false);
        return result.Data ?? (IReadOnlyList<T>)Array.Empty<T>();
    }

    public async Task<PagedList<T>> PageAsync<T>(string path, int page, int limit, string? filter, CancellationToken ct)
    {
        if (page < 1) throw new ArgumentOutOfRangeException(nameof(page), "Pages start at 1.");
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit), "Limit must be between 1 and 100.");

        var url = path + "?page=" + page.ToString(CultureInfo.InvariantCulture)
                       + "&limit=" + limit.ToString(CultureInfo.InvariantCulture) + filter;
        var result = await SendAsync<List<T>>(HttpMethod.Get, url, null, _options.Timeout, null, ct).ConfigureAwait(false);
        return new PagedList<T>(result.Data ?? (IReadOnlyList<T>)Array.Empty<T>(), result.Total, page, limit);
    }

    public async IAsyncEnumerable<T> AllAsync<T>(string path, int limit, string? filter,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        for (var page = 1; ; page++)
        {
            var list = await PageAsync<T>(path, page, limit, filter, ct).ConfigureAwait(false);
            foreach (var item in list.Items) yield return item;
            if (!list.HasMore) yield break;
        }
    }

    // ─── Core ───────────────────────────────────────────────────────────────

    private readonly struct Result<T>(T? data, int? total)
    {
        public readonly T? Data = data;
        public readonly int? Total = total;
    }

    private async Task<Result<T>> SendAsync<T>(HttpMethod method, string path, byte[]? body, TimeSpan timeout,
        string? language, CancellationToken ct)
    {
        var url = _baseUrl + path;
        var isRead = method == HttpMethod.Get;
        var reauthenticated = false;

        for (var attempt = 0; ; attempt++)
        {
            var token = await _tokens.GetAsync(ct).ConfigureAwait(false);
            ShipinkException? error;

            using (var request = new HttpRequestMessage(method, url))
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                AddCommonHeaders(request);
                if (language is not null) request.Headers.TryAddWithoutValidation("X-Language", language);
                if (body is not null) request.Content = JsonContent(body);
                limit.CancelAfter(timeout);

                try
                {
                    using var response = await _client()
                        .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
                    var status = (int)response.StatusCode;
                    var bytes = await ReadBytesAsync(response, limit.Token).ConfigureAwait(false);

                    if (status == 401 && !reauthenticated)
                    {
                        // The token was rejected before its time: get a new one and try once more.
                        reauthenticated = true;
                        _tokens.Invalidate(token);
                        attempt--;
                        continue;
                    }

                    if (status is >= 200 and < 300 && TryReadData<T>(bytes, status, out var result)) return result;
                    error = ReadError(status, bytes);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    // Our own time limit, not the caller's cancellation. Never repeated: the request may have gone through.
                    throw new TimeoutException(
                        $"Shipink did not answer {method} {path} within {timeout.TotalSeconds:0} seconds. " +
                        "The request may still have been processed; check before sending it again.");
                }
                catch (HttpRequestException) when (isRead && attempt < _options.MaxRetries)
                {
                    error = null;
                }
            }

            // error == null: a read failed on the network, which is always safe to repeat.
            var retry = attempt < _options.MaxRetries
                        && (error is null || error.IsRetryable || (isRead && error.StatusCode is 502 or 503 or 504));
            if (!retry) throw error!;

            await _options.Delay(TimeSpan.FromSeconds(1 << Math.Min(attempt, 20)), ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Responses are wrapped as {success, meta, data}. The docs show some of them unwrapped,
    /// so a body that is not a wrapper is read as the data itself.
    /// </summary>
    private static bool TryReadData<T>(byte[] bytes, int status, out Result<T> result)
    {
        result = default;
        if (bytes.Length == 0) return true;

        Envelope<T>? envelope = null;
        try
        {
            envelope = JsonSerializer.Deserialize(bytes, Json<Envelope<T>>.Info);
        }
        catch (JsonException)
        {
            // Not a wrapper (for example a bare array).
        }

        if (envelope is not null)
        {
            if (envelope.Success == false) return false;
            if (envelope.Data is not null || envelope.Meta is not null || envelope.Success is not null)
            {
                result = new Result<T>(envelope.Data, envelope.Meta?.Total);
                return true;
            }
        }

        try
        {
            result = new Result<T>(JsonSerializer.Deserialize(bytes, Json<T>.Info), null);
            return true;
        }
        catch (JsonException ex)
        {
            throw new ShipinkException(status, null, "Shipink returned a response that could not be read.",
                null, Snippet(bytes), ex);
        }
    }

    private static ShipinkException ReadError(int status, byte[] bytes)
    {
        ErrorBody? body = null;
        try
        {
            if (bytes.Length > 0) body = JsonSerializer.Deserialize(bytes, Json<ErrorBody>.Info);
        }
        catch (JsonException)
        {
            // Gateway errors (401, 502) can be empty or not JSON.
        }

        return new ShipinkException(
            status,
            FirstNonEmpty(body?.Meta?.Code, body?.Error),
            FirstNonEmpty(body?.Meta?.Message, body?.Message, body?.ErrorDescription)
                ?? $"Shipink request failed with HTTP {status}.",
            body?.Meta?.Details,
            Snippet(bytes));
    }

    private static ShipinkException NoData(string path) =>
        new(200, null, $"Shipink answered {path} without data.");

    // ─── Shared helpers ─────────────────────────────────────────────────────

    internal static void AddCommonHeaders(HttpRequestMessage request)
    {
        request.Headers.Accept.Add(AcceptJson);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
    }

    internal static ByteArrayContent JsonContent(byte[] utf8)
    {
        var content = new ByteArrayContent(utf8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return content;
    }

    internal static Task<byte[]> ReadBytesAsync(HttpResponseMessage response, CancellationToken ct)
    {
#if NET
        return response.Content.ReadAsByteArrayAsync(ct);
#else
        return ReadWithCancellationAsync(response, ct);
#endif
    }

#if !NET
    private static async Task<byte[]> ReadWithCancellationAsync(HttpResponseMessage response, CancellationToken ct)
    {
        // On .NET Framework a response without a body has no content at all.
        if (response.Content is null) return Array.Empty<byte>();

        // No cancellable read on older runtimes: dropping the response aborts it.
        using (ct.Register(static r => ((HttpResponseMessage)r!).Dispose(), response))
        {
            try
            {
                return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            }
            catch (Exception) when (ct.IsCancellationRequested)
            {
                throw new OperationCanceledException(ct);
            }
        }
    }
#endif

    internal static string? FirstNonEmpty(string? a, string? b, string? c = null) =>
        !string.IsNullOrEmpty(a) ? a : !string.IsNullOrEmpty(b) ? b : !string.IsNullOrEmpty(c) ? c : null;

    internal static string? Snippet(byte[] bytes) =>
        bytes.Length == 0 ? null : Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 2048));

    internal static string Id(string id, string name)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A value is required.", name);
        return Uri.EscapeDataString(id);
    }
}
