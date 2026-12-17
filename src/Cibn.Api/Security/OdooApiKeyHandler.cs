using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Cibn.Api.Configuration;
using Cibn.Api.Exceptions;
using Cibn.Api.Middleware;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Cibn.Api.Security;

/// <summary>
/// Authenticates Odoo by the read-only key in the <c>X-API-Key</c> header. Only SHA-256 hashes of valid keys are
/// configured (<see cref="OdooApiKeyOptions"/>); with none configured, every key is rejected.
/// Endpoints opt in through <see cref="ReadAccess.Policy"/>.
/// </summary>
public sealed class OdooApiKeyHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<OdooApiKeyOptions> keyOptions) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string HeaderName = "X-API-Key";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var key))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (!IsValid(key.ToString(), keyOptions.Value.Sha256Hashes))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid API key"));
        }

        var identity = new ClaimsIdentity([new Claim("client", "odoo"), new Claim("scope", "read")], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) =>
        ErrorResponseWriter.WriteAsync(Context, new HttpException("Invalid API key", 401));

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        ErrorResponseWriter.WriteAsync(Context, new HttpException("API key is read-only", 403));

    /// <summary>Compares the key with a comma-separated list of SHA-256 hashes (hex). Malformed entries are ignored.</summary>
    internal static bool IsValid(string key, string configuredHashes)
    {
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        var provided = SHA256.HashData(Encoding.UTF8.GetBytes(key));

        return configuredHashes
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(hash => hash.Length == SHA256.HashSizeInBytes * 2 && hash.All(char.IsAsciiHexDigit))
            .Any(hash => CryptographicOperations.FixedTimeEquals(provided, Convert.FromHexString(hash)));
    }
}
