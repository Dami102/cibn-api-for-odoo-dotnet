namespace Cibn.Api.Configuration;

// Strongly-typed views over the same environment variables the original Node API used.
// They are bound from IConfiguration (environment variables), see ServiceCollectionExtensions.

public sealed class JwtOptions
{
    /// <summary><c>JWT_SECRET</c> – signs access tokens (HS256).</summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary><c>REFRESH_TOKEN_SECRET</c> – signs refresh tokens (HS256).</summary>
    public string RefreshSecret { get; set; } = string.Empty;

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromHours(1);
    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(7);
}

public sealed class OdooApiKeyOptions
{
    /// <summary>
    /// <c>ODOO_API_KEY_SHA256</c> – SHA-256 hash (hex) of Odoo's read-only API key for this environment. More than one,
    /// separated by commas, is only needed while a key is being replaced.
    /// </summary>
    public string Sha256Hashes { get; set; } = string.Empty;
}

public sealed class RateLimitOptions
{
    /// <summary><c>RATE_LIMIT_API_KEY_PER_MIN</c> – requests a minute for each valid Odoo API key.</summary>
    public int ApiKeyPerMinute { get; set; } = 300;

    /// <summary><c>RATE_LIMIT_IP_PER_MIN</c> – requests a minute for each IP without a valid key.</summary>
    public int IpPerMinute { get; set; } = 100;

    /// <summary><c>RATE_LIMIT_AUTH_PER_15_MIN</c> – login, register and refresh-token requests per IP every 15 minutes.</summary>
    public int AuthPer15Minutes { get; set; } = 10;
}
