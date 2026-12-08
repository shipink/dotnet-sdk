using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Shipink;

/// <summary>
/// Logs in once, keeps the token, and renews it shortly before it expires.
/// Callers that arrive while a renewal is running wait for it instead of starting their own.
/// </summary>
internal sealed class TokenProvider
{
    private sealed class State(string? access, string? refresh, DateTimeOffset expiresAt)
    {
        public readonly string? Access = access;
        public readonly string? Refresh = refresh;
        public readonly DateTimeOffset ExpiresAt = expiresAt;
    }

    private readonly Func<HttpClient> _client;
    private readonly ShipinkOptions _options;
    private readonly string _url;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private State? _state;

    public TokenProvider(Func<HttpClient> client, ShipinkOptions options, string baseUrl)
    {
        _client = client;
        _options = options;
        _url = baseUrl + "/token";
    }

    public ValueTask<string> GetAsync(CancellationToken ct)
    {
        var s = Volatile.Read(ref _state);
        if (s?.Access is { } token && _options.Clock() < s.ExpiresAt) return new ValueTask<string>(token);
        return new ValueTask<string>(RenewAsync(ct));
    }

    /// <summary>Called when the API rejected <paramref name="token"/>: the next call gets a new one.</summary>
    public void Invalidate(string token)
    {
        var s = Volatile.Read(ref _state);
        if (s is not null && s.Access == token)
            Interlocked.CompareExchange(ref _state, new State(null, s.Refresh, default), s);
    }

    private async Task<string> RenewAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var s = Volatile.Read(ref _state);
            if (s?.Access is { } current && _options.Clock() < s.ExpiresAt) return current;

            TokenBody? token = null;
            if (!string.IsNullOrEmpty(s?.Refresh))
            {
                token = await RequestAsync(new TokenRequest { RefreshToken = s!.Refresh }, throwOnFailure: false, ct).ConfigureAwait(false);
                // Rejected: do not offer it again, even if the login below fails.
                if (token is null) Volatile.Write(ref _state, new State(null, null, default));
            }

            // No refresh token, or it expired too: full login.
            token ??= await RequestAsync(
                new TokenRequest { Username = _options.Username, Password = _options.Password },
                throwOnFailure: true, ct).ConfigureAwait(false);

            var lifetime = token!.ExpiresIn is > 0 ? token.ExpiresIn.Value : 300;
            var margin = Math.Min(60, lifetime / 2);
            Volatile.Write(ref _state,
                new State(token.AccessToken, token.RefreshToken, _options.Clock().AddSeconds(lifetime - margin)));
            return token.AccessToken!;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<TokenBody?> RequestAsync(TokenRequest body, bool throwOnFailure, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _url);
        request.Content = ShipinkHttp.JsonContent(JsonSerializer.SerializeToUtf8Bytes(body, Json<TokenRequest>.Info));
        ShipinkHttp.AddCommonHeaders(request);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_options.Timeout);

        int status;
        byte[] bytes;
        try
        {
            using var response = await _client().SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            status = (int)response.StatusCode;
            bytes = await ShipinkHttp.ReadBytesAsync(response, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Shipink did not answer the login request within {_options.Timeout.TotalSeconds:0} seconds.");
        }

        TokenBody? parsed = null;
        try
        {
            if (bytes.Length > 0) parsed = JsonSerializer.Deserialize(bytes, Json<TokenBody>.Info);
        }
        catch (JsonException)
        {
            // Gateway error pages are not JSON.
        }

        var token = parsed?.Data ?? parsed;
        if (status is >= 200 and < 300 && !string.IsNullOrEmpty(token?.AccessToken)) return token;

        // Only these say the credentials were turned down. A 5xx or 429 says nothing about them.
        var rejected = status is 400 or 401 or 403;
        if (rejected && !throwOnFailure) return null;

        // /token speaks OAuth: {"error": "invalid_grant", "error_description": "..."}.
        var code = ShipinkHttp.FirstNonEmpty(parsed?.Error, parsed?.Meta?.Code);
        var message = ShipinkHttp.FirstNonEmpty(parsed?.ErrorDescription, parsed?.Meta?.Message, parsed?.Message)
                      ?? $"Shipink login failed with HTTP {status}.";
        throw rejected
            ? new ShipinkAuthenticationException(status, code, message, ShipinkHttp.Snippet(bytes))
            : new ShipinkException(status, code, message, null, ShipinkHttp.Snippet(bytes));
    }
}
