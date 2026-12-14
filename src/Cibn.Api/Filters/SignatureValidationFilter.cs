using System.Security.Cryptography;
using System.Text;
using Cibn.Api.Configuration;
using Cibn.Api.Exceptions;
using Cibn.Api.Security;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Cibn.Api.Filters;

/// <summary>
/// Guards the eBills endpoints (<c>/api/validate</c>, <c>/api/notification</c>). The caller must send
/// <list type="bullet">
/// <item><c>Authorization</c>: base64 of the biller name (<c>BILLER_NAME</c>), with no scheme prefix;</item>
/// <item><c>signature</c>: SHA-256 of today's UTC date (yyyyMMdd) followed by the AES secret.</item>
/// </list>
/// Failures are returned as encrypted 401 bodies (see <see cref="Middleware.ErrorResponseWriter"/>).
/// </summary>
public sealed class SignatureValidationFilter(
    IKeyService keys,
    IOptions<BillerOptions> billerOptions,
    ILogger<SignatureValidationFilter> logger) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var headers = context.HttpContext.Request.Headers;
        var billerName = billerOptions.Value.Name;
        if (string.IsNullOrEmpty(billerName))
        {
            throw new InvalidOperationException("BILLER_NAME is not configured.");
        }

        var authorization = headers.Authorization.ToString();
        var signature = headers["signature"].ToString();

        logger.LogDebug(
            "Validating eBills request: signature method {SignatureMethod}, hash header present: {HasHash}",
            headers["signature_meth"].ToString(),
            headers.ContainsKey("hash"));

        var expectedAuthorization = Convert.ToBase64String(Encoding.UTF8.GetBytes(billerName));
        if (!SecureEquals(authorization, expectedAuthorization))
        {
            throw new HttpValidationError(401, "Invalid Biller Information", ["Invalid Information"]);
        }

        var expectedSignature = await keys.GenerateSignatureAsync(context.HttpContext.RequestAborted);
        if (!SecureEquals(signature, expectedSignature))
        {
            logger.LogWarning("eBills signature mismatch");
            throw new HttpValidationError(401, "Invalid Signature", ["Signature mismatch"]);
        }
    }

    private static bool SecureEquals(string provided, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));
}
