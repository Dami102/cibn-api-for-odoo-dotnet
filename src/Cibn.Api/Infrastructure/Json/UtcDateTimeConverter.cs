using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cibn.Api.Infrastructure.Json;

/// <summary>
/// Reads and writes <see cref="DateTime"/> exactly like JavaScript's <c>Date.prototype.toISOString()</c>:
/// always UTC, always with milliseconds and a trailing <c>Z</c> (e.g. <c>2024-01-15T10:30:00.000Z</c>).
/// Values with an unspecified kind (what SQL Server <c>datetime</c> columns produce) are treated as UTC,
/// which is also what the original Node/TypeORM service did.
/// </summary>
public sealed class UtcDateTimeConverter : JsonConverter<DateTime>
{
    private const string Format = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        if (!DateTime.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var value))
        {
            throw new JsonException($"'{text}' is not a valid date.");
        }

        return value;
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        var utc = value.Kind == DateTimeKind.Local
            ? value.ToUniversalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        writer.WriteStringValue(utc.ToString(Format, CultureInfo.InvariantCulture));
    }
}
