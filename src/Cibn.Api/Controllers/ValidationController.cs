using System.Globalization;
using System.Text;
using System.Text.Json;
using Cibn.Api.Configuration;
using Cibn.Api.Dtos;
using Cibn.Api.Entities;
using Cibn.Api.Exceptions;
using Cibn.Api.Filters;
using Cibn.Api.Infrastructure.Json;
using Cibn.Api.Security;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Cibn.Api.Controllers;

/// <summary>eBills customer validation.</summary>
[ApiController]
[Route("api/validate")]
public class ValidationController(
    IMembersOdooViewService membersView,
    IKeyService keys,
    IOptions<BillerOptions> billerOptions,
    ILogger<ValidationController> logger) : ControllerBase
{
    private const string EncryptedContentType = "text/html; charset=utf-8";

    /// <summary>Validate customer data.</summary>
    /// <remarks>
    /// Accepts the AES-encrypted validation request in the <c>hash</c> header (hex), and requires the
    /// <c>Authorization</c> (base64 biller name) and <c>signature</c> headers. The response body is the encrypted result.
    /// </remarks>
    [HttpPost]
    [ServiceFilter<SignatureValidationFilter>]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType<string>(StatusCodes.Status400BadRequest, "text/html")]
    [ProducesResponseType<string>(StatusCodes.Status500InternalServerError, "text/html")]
    public async Task<IActionResult> Validate(CancellationToken cancellationToken)
    {
        var encryptedBody = Request.Headers["hash"].ToString();
        if (string.IsNullOrEmpty(encryptedBody))
        {
            return new ContentResult { StatusCode = 400, Content = "Empty Body", ContentType = EncryptedContentType };
        }

        var decrypted = await keys.DecryptAsync(encryptedBody, cancellationToken);
        var request = JsonSerializer.Deserialize<ValidationRequestPayload>(decrypted, CibnJson.Payload)
                      ?? throw new InvalidOperationException("The decrypted validation request is empty.");
        logger.LogDebug("Validation request for product {ProductName}", request.ProductName);

        // BUSINESS LOGIC (VALIDATION)
        request.Params.TryGetValue("Membership No", out var membershipNo);
        var memberId = JsNumber.From(membershipNo);
        if (double.IsNaN(memberId))
        {
            throw new HttpValidationError(401, "Invalid Member ID", ["Member ID must valid"], null, request.Params);
        }

        var member = memberId is >= int.MinValue and <= int.MaxValue && memberId == Math.Floor(memberId)
            ? await membersView.GetByMemberIdAsync((int)memberId, cancellationToken)
            : null;

        if (member is null)
        {
            throw new HttpValidationError(401, "Invalid Member ID", ["Member ID must be valid"], null, request.Params);
        }

        if (request.ProductName == "Annual Subscription" && !AmountsMatch(member.AnnualSub, request.Amount))
        {
            throw new HttpValidationError(
                402,
                "Subscription Amoount Mismatch",
                ["The Annual Subscription amount does not match"],
                null,
                request.Params);
        }

        if (request.ProductName == "Arrears" && !AmountsMatch(member.Arrears, request.Amount))
        {
            throw new HttpValidationError(
                403,
                "Arrears Amount Mismatch",
                ["The Arrears amount does not match"],
                null,
                request.Params);
        }

        var response = new ValidationResponsePayload
        {
            Message = "Success",
            Amount = request.Amount,
            HasError = false,
            Params = new Dictionary<string, JsonElement>(request.Params),
            ErrorMessages = [],
        };

        var encrypted = await keys.EncryptAsync(JsonSerializer.Serialize(response, CibnJson.Payload), cancellationToken);
        return new ContentResult { StatusCode = 200, Content = encrypted, ContentType = EncryptedContentType };
    }

    /// <summary>Send encrypted sample data.</summary>
    /// <remarks>
    /// Returns a sample validation request already encrypted, together with the hmac, signature and Authorization
    /// value that go with it. Intended for testing the integration.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<Dtos.Responses.ErrorResponseDto>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SendEncryptedData(CancellationToken cancellationToken)
    {
        var sample = new ValidationRequestPayload
        {
            SourceBankCode = "999990",
            SourceBankName = "ebillsBank",
            InstitutionCode = "999998",
            ChannelCode = "6",
            BillerId = "7a2e5f59-088c-1520-fe3d-3a1d672f503a",
            BillerName = "The Chartered Institute of Bankers of Nigeria",
            ProductID = "83f026d2-45ed-d88e-1bcb-3a1d673729f2",
            ProductName = "Annual Subscription",
            Amount = 3000.0,
            ValidationEndpoint = "https://cibn-api-for-odoo.onrender.com/api/validate/",
            Params = new Dictionary<string, JsonElement>
            {
                ["Membership No"] = JsonSerializer.SerializeToElement("102637"),
            },
        };

        var billerName = billerOptions.Value.Name;
        if (string.IsNullOrEmpty(billerName))
        {
            throw new InvalidOperationException("BILLER_NAME is not configured.");
        }

        var encryptedData = await keys.EncryptAsync(JsonSerializer.Serialize(sample, CibnJson.Payload), cancellationToken);
        var hmac = await keys.GenerateHmacSignatureAsync(encryptedData, cancellationToken);
        var signature = await keys.GenerateSignatureAsync(cancellationToken);
        var expectedAuth = Convert.ToBase64String(Encoding.UTF8.GetBytes(billerName.ToLowerInvariant()));

        return Ok(new { encryptedData, hmac, signature, expectedAuth });
    }

    /// <summary>
    /// Mirrors JavaScript's loose <c>!=</c> between a database number and the requested amount:
    /// two missing values are equal, one missing value is not.
    /// </summary>
    private static bool AmountsMatch(decimal? stored, double? requested)
    {
        if (stored is null || requested is null)
        {
            return stored is null && requested is null;
        }

        return (double)stored.Value == requested.Value;
    }
}

/// <summary>Converts a JSON value to a number the way JavaScript's <c>Number(value)</c> does.</summary>
internal static class JsNumber
{
    public static double From(JsonElement? element)
    {
        if (element is not { } value)
        {
            return double.NaN; // Number(undefined)
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Number:
                return value.GetDouble();

            case JsonValueKind.String:
                var text = value.GetString()!.Trim();
                if (text.Length == 0)
                {
                    return 0; // Number("") === 0
                }

                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : double.NaN;

            case JsonValueKind.True:
                return 1;

            case JsonValueKind.False:
            case JsonValueKind.Null:
                return 0;

            default:
                return double.NaN;
        }
    }
}
