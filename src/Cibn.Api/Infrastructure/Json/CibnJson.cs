using System.Text.Encodings.Web;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cibn.Api.Infrastructure.Json;

/// <summary>Shared serializer settings so every JSON surface of the API behaves the same way.</summary>
public static class CibnJson
{
    /// <summary>Applied to MVC, to error responses and to anything else that writes the public JSON API.</summary>
    public static void ConfigureApi(JsonSerializerOptions options)
    {
        ConfigureShared(options);
        options.PropertyNameCaseInsensitive = true;

        // These types carry both memberId and Memberid, which case-insensitive options cannot hold.
        var caseSensitive = new JsonSerializerOptions();
        ConfigureShared(caseSensitive);
        options.Converters.Add(new CaseSensitiveConverter<MemberResponseDto>(caseSensitive));
        options.Converters.Add(new CaseSensitiveConverter<MemberDetailedResponseDto>(caseSensitive));
        options.Converters.Add(new CaseSensitiveConverter<MembersOdooView>(caseSensitive));
        options.Converters.Add(new CaseSensitiveConverter<VwOutstandingsDto>(caseSensitive));
    }

    private static void ConfigureShared(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.Never;

        // Like JSON.stringify: don't \u-escape characters such as '+', '<' or non-ASCII letters. Safe because these
        // bodies are JSON, never embedded in HTML.
        options.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;

        options.Converters.Add(new UtcDateTimeConverter());
        options.Converters.Add(new NormalizedDecimalConverter());
    }

    /// <summary>
    /// Settings for the eBills (encrypted) payloads and the keys file. Property names are written exactly as
    /// declared (PascalCase / explicit <c>[JsonPropertyName]</c>), and non-ASCII / HTML characters are not escaped,
    /// mirroring <c>JSON.stringify</c>.
    /// </summary>
    public static JsonSerializerOptions Payload { get; } = CreatePayloadOptions();

    /// <summary>Pretty-printed with two-space indentation and "\n" newlines, like <c>JSON.stringify(x, null, 2)</c>.</summary>
    public static JsonSerializerOptions PayloadIndented { get; } = CreatePayloadOptions(indented: true);

    public static JsonSerializerOptions Api { get; } = CreateApiOptions();

    private static JsonSerializerOptions CreateApiOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        ConfigureApi(options);
        return options;
    }

    private static JsonSerializerOptions CreatePayloadOptions(bool indented = false)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = null,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = indented,
            NewLine = "\n",
        };
        return options;
    }
}
