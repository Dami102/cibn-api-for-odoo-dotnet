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

public sealed class FtpOptions
{
    public string Host { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public int Port { get; set; } = 21;

    /// <summary>Where the shared AES key file lives on the FTP server.</summary>
    public string KeysFilePath { get; set; } = "/httpdocs/api/ebills/keys.json";
}

public sealed class MailOptions
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; }
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;

    /// <summary>Recipient of the regenerated encryption keys (<c>MAIL_TO</c>).</summary>
    public string To { get; set; } = string.Empty;
}

public sealed class BillerOptions
{
    /// <summary><c>BILLER_NAME</c> – its base64 form is the expected <c>Authorization</c> header on eBills calls.</summary>
    public string? Name { get; set; }
}

public sealed class OdooApiKeyOptions
{
    /// <summary>
    /// <c>ODOO_API_KEY_SHA256</c> – SHA-256 hash (hex) of Odoo's read-only API key for this environment. More than one,
    /// separated by commas, is only needed while a key is being replaced.
    /// </summary>
    public string Sha256Hashes { get; set; } = string.Empty;
}

public sealed class KeyStoreOptions
{
    /// <summary>Local cache of the AES key set. Defaults to <c>keys.json</c> next to the application binaries.</summary>
    public string FilePath { get; set; } = Path.Combine(AppContext.BaseDirectory, "keys.json");
}
