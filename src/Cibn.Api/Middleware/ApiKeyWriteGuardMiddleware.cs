using Cibn.Api.Exceptions;
using Cibn.Api.Security;

namespace Cibn.Api.Middleware;

/// <summary>
/// Refuses any write that carries an API key, including to paths that have no write route (which would otherwise
/// answer 404 "Cannot POST"). A wrong key is 401, a right one 403. Login and registration are not covered: they do
/// not use the key.
/// </summary>
public sealed class ApiKeyWriteGuardMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, Microsoft.Extensions.Options.IOptions<Configuration.OdooApiKeyOptions> options)
    {
        var request = context.Request;
        var isRead = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method);

        if (isRead
            || !request.Headers.TryGetValue(OdooApiKeyHandler.HeaderName, out var key)
            || request.Path.StartsWithSegments("/api/auth", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var error = OdooApiKeyHandler.IsValid(key.ToString(), options.Value.Sha256Hashes)
            ? new HttpException("API key is read-only", 403)
            : new HttpException("Invalid API key", 401);

        await ErrorResponseWriter.WriteAsync(context, error);
    }
}
