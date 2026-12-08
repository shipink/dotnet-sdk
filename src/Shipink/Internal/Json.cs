using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Shipink;

/// <summary>
/// Compile-time JSON metadata for every type that crosses the wire: no reflection at run time,
/// which keeps start-up fast and the library safe to trim and to compile ahead of time.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    NumberHandling = JsonNumberHandling.AllowReadingFromString,
    Converters = new[] { typeof(LenientDateConverter) })]
[JsonSerializable(typeof(TokenRequest))]
[JsonSerializable(typeof(TokenBody))]
[JsonSerializable(typeof(ErrorBody))]
[JsonSerializable(typeof(Envelope<object>))]
[JsonSerializable(typeof(OrderCreateRequest))]
[JsonSerializable(typeof(OrderUpdateRequest))]
[JsonSerializable(typeof(Envelope<Order>))]
[JsonSerializable(typeof(Envelope<List<Order>>))]
[JsonSerializable(typeof(ShipmentCreateRequest))]
[JsonSerializable(typeof(Envelope<Shipment>))]
[JsonSerializable(typeof(Envelope<List<Shipment>>))]
[JsonSerializable(typeof(RateRequest))]
[JsonSerializable(typeof(Envelope<List<Rate>>))]
[JsonSerializable(typeof(Envelope<Tracking>))]
[JsonSerializable(typeof(AddressBookRequest))]
[JsonSerializable(typeof(Envelope<AddressBookEntry>))]
[JsonSerializable(typeof(Envelope<List<AddressBookEntry>>))]
[JsonSerializable(typeof(WarehouseRequest))]
[JsonSerializable(typeof(Envelope<Warehouse>))]
[JsonSerializable(typeof(Envelope<List<Warehouse>>))]
[JsonSerializable(typeof(Envelope<List<Carrier>>))]
[JsonSerializable(typeof(Envelope<List<CarrierService>>))]
[JsonSerializable(typeof(Envelope<List<CarrierAccount>>))]
[JsonSerializable(typeof(Envelope<List<Card>>))]
internal sealed partial class ShipinkJsonContext : JsonSerializerContext
{
}

/// <summary>Resolves the metadata of a type once and keeps it in a static field.</summary>
internal static class Json<T>
{
    public static readonly JsonTypeInfo<T> Info =
        (JsonTypeInfo<T>?)ShipinkJsonContext.Default.GetTypeInfo(typeof(T))
        ?? throw new InvalidOperationException($"No JSON metadata registered for {typeof(T)}.");
}

/// <summary>
/// Reads dates without failing the whole response on an empty or odd value, and maps the
/// API's "no date" (year 1) to null.
/// </summary>
internal sealed class LenientDateConverter : JsonConverter<DateTimeOffset?>
{
    public override DateTimeOffset? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
        {
            // Step over the whole value, or the fields after it cannot be read.
            var depth = reader.CurrentDepth;
            while (reader.Read() && reader.CurrentDepth > depth) { }
            return null;
        }
        if (reader.TokenType != JsonTokenType.String) return null;

        if (!reader.TryGetDateTimeOffset(out var value))
        {
            var text = reader.GetString();
            if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out value))
                return null;
        }

        return value.Year <= 1 ? null : value;
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset? value, JsonSerializerOptions options)
    {
        if (value is { } v) writer.WriteStringValue(v);
        else writer.WriteNullValue();
    }
}
