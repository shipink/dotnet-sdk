using System;
using System.Collections.Generic;

namespace Shipink;

/// <summary>Error codes the API documents in <c>meta.code</c>.</summary>
public static class ShipinkErrorCodes
{
    public const string InvalidInput = "INVALID_INPUT";
    public const string NotFound = "NOT_FOUND";

    /// <summary>One of your own carrier accounts has wrong credentials; the message names the carrier.</summary>
    public const string CredentialsInvalid = "CREDENTIALS_INVALID";

    /// <summary>The carrier is unreachable. No shipment was created and any charge was reverted.</summary>
    public const string CarrierUnavailable = "CARRIER_UNAVAILABLE";

    /// <summary>The carrier did not answer in time. No shipment was created and any charge was reverted.</summary>
    public const string CarrierRequestTimeout = "SHIPMENT_CARRIER_REQUEST_TIMEOUT";
}

/// <summary>One entry of <c>meta.details</c>.</summary>
public sealed class ShipinkErrorDetail
{
    /// <summary>The field that failed, or <c>carrier_error</c> for a message that comes from the carrier.</summary>
    public string? Field { get; set; }

    public string? Error { get; set; }
}

/// <summary>The API answered with an error.</summary>
public class ShipinkException : Exception
{
    private static readonly IReadOnlyList<ShipinkErrorDetail> NoDetails = Array.Empty<ShipinkErrorDetail>();

    public ShipinkException(int statusCode, string? code, string message,
        IReadOnlyList<ShipinkErrorDetail>? details = null, string? responseBody = null, Exception? inner = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
        Code = code;
        Details = details ?? NoDetails;
        ResponseBody = responseBody;
    }

    /// <summary>HTTP status of the response.</summary>
    public int StatusCode { get; }

    /// <summary>
    /// Stable, machine-readable code (<see cref="ShipinkErrorCodes"/>). Branch on this, not on
    /// <see cref="Exception.Message"/>, which is localized. Null when the response carried none.
    /// </summary>
    public string? Code { get; }

    /// <summary>Field-level errors.</summary>
    public IReadOnlyList<ShipinkErrorDetail> Details { get; }

    /// <summary>Start of the raw response body, for diagnostics.</summary>
    public string? ResponseBody { get; }

    /// <summary>
    /// True when the API says nothing happened and the same request can be sent again
    /// (<see cref="ShipinkErrorCodes.CarrierUnavailable"/>, <see cref="ShipinkErrorCodes.CarrierRequestTimeout"/>).
    /// </summary>
    public bool IsRetryable =>
        Code == ShipinkErrorCodes.CarrierUnavailable || Code == ShipinkErrorCodes.CarrierRequestTimeout;

    /// <summary>The carrier's own message, when the error came from the carrier. Worth showing to the user.</summary>
    public string? CarrierError
    {
        get
        {
            foreach (var d in Details)
                if (d.Field == "carrier_error") return d.Error;
            return null;
        }
    }
}

/// <summary>Login failed: wrong username or password, or the account cannot sign in.</summary>
public sealed class ShipinkAuthenticationException : ShipinkException
{
    public ShipinkAuthenticationException(int statusCode, string? code, string message, string? responseBody = null)
        : base(statusCode, code, message, null, responseBody)
    {
    }
}
