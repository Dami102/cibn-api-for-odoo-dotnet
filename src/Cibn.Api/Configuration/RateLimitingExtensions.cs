using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Cibn.Api.Exceptions;
using Cibn.Api.Middleware;
using Cibn.Api.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace Cibn.Api.Configuration;

/// <summary>
/// Rate limits, counted in memory on each instance:
/// <list type="bullet">
/// <item>a valid Odoo API key: <see cref="RateLimitOptions.ApiKeyPerMinute"/> a minute, per key;</item>
/// <item>everyone else on <c>/api</c>, including invalid keys: <see cref="RateLimitOptions.IpPerMinute"/> a minute, per IP;</item>
/// <item><c>/api/auth</c>, on top of that: <see cref="RateLimitOptions.AuthPer15Minutes"/> every 15 minutes, per IP.</item>
/// </list>
/// Invalid keys count against the IP so that making up a new key does not buy a new allowance.
/// </summary>
public static class RateLimitingExtensions
{
    public const string TooManyRequestsMessage = "Too many requests, try again later";

    public static IServiceCollection AddCibnRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitOptions>().Configure<IConfiguration>((options, config) =>
        {
            options.ApiKeyPerMinute = PositiveOr(config["RATE_LIMIT_API_KEY_PER_MIN"], options.ApiKeyPerMinute);
            options.IpPerMinute = PositiveOr(config["RATE_LIMIT_IP_PER_MIN"], options.IpPerMinute);
            options.AuthPer15Minutes = PositiveOr(config["RATE_LIMIT_AUTH_PER_15_MIN"], options.AuthPer15Minutes);
        });

        // Azure App Service sits in front of the app. Trust its one hop so the caller's own IP is counted, not the
        // proxy's. Azure's front-end addresses are not known in advance, so no proxy list is kept.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(ApiLimiter(), AuthLimiter());
            options.OnRejected = async (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await ErrorResponseWriter.WriteAsync(context.HttpContext, new HttpException(TooManyRequestsMessage, 429));
            };
        });

        return services;
    }

    private static PartitionedRateLimiter<HttpContext> ApiLimiter() =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            if (!context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
            {
                return RateLimitPartition.GetNoLimiter("unlimited");
            }

            var limits = LimitsFor(context);
            var key = ValidApiKey(context);

            return key is not null
                // Kept under the key's hash, so the key itself is never held in memory as a partition name.
                ? FixedWindow($"key:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)))}", limits.ApiKeyPerMinute, TimeSpan.FromMinutes(1))
                : FixedWindow($"ip:{ClientIp(context)}", limits.IpPerMinute, TimeSpan.FromMinutes(1));
        });

    private static PartitionedRateLimiter<HttpContext> AuthLimiter() =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            context.Request.Path.StartsWithSegments("/api/auth", StringComparison.OrdinalIgnoreCase)
                ? FixedWindow($"auth:{ClientIp(context)}", LimitsFor(context).AuthPer15Minutes, TimeSpan.FromMinutes(15))
                : RateLimitPartition.GetNoLimiter("unlimited"));

    private static RateLimitPartition<string> FixedWindow(string partition, int limit, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = window,
            QueueLimit = 0,
            AutoReplenishment = true,
        });

    private static RateLimitOptions LimitsFor(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

    /// <summary>The X-API-Key header when it matches ODOO_API_KEY_SHA256; otherwise null.</summary>
    private static string? ValidApiKey(HttpContext context)
    {
        if (!context.Request.Headers.TryGetValue(OdooApiKeyHandler.HeaderName, out var header))
        {
            return null;
        }

        var hashes = context.RequestServices.GetRequiredService<IOptions<OdooApiKeyOptions>>().Value.Sha256Hashes;
        var key = header.ToString();
        return OdooApiKeyHandler.IsValid(key, hashes) ? key : null;
    }

    private static string ClientIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static int PositiveOr(string? raw, int fallback) =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value > 0 ? value : fallback;
}
