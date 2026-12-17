using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cibn.Api.Infrastructure.Json;

/// <summary>
/// Reads and writes <typeparamref name="T"/> with case-sensitive property names. The API's own options are
/// case-insensitive, which makes <c>System.Text.Json</c> refuse a type that has both <c>memberId</c> and
/// <c>Memberid</c>. The member responses carry both spellings, so they go through this converter.
/// </summary>
public sealed class CaseSensitiveConverter<T>(JsonSerializerOptions caseSensitive) : JsonConverter<T>
{
    public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<T>(ref reader, caseSensitive);

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, value!.GetType(), caseSensitive);
}
