using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cibn.Api.Infrastructure.Json;

/// <summary>
/// Writes decimals without trailing zeros (<c>5000.00</c> becomes <c>5000</c>, <c>12.50</c> becomes <c>12.5</c>),
/// which is how the original Node API serialised SQL Server decimals (they were plain JS numbers).
/// This keeps numeric typing stable for downstream consumers such as Odoo/Python (int vs float).
/// </summary>
public sealed class NormalizedDecimalConverter : JsonConverter<decimal>
{
    // Multiplying by 1.000...0 (28 zeros) strips trailing zeros from the decimal's scale.
    private const decimal Normalizer = 1.000000000000000000000000000000000m;

    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetDecimal();

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value / Normalizer);
}
