using Cibn.Api.Exceptions;

namespace Cibn.Api.Middleware;

/// <summary>
/// Catches anything thrown by the pipeline and renders it through <see cref="ErrorResponseWriter"/>, so controllers and
/// services can simply throw <see cref="HttpException"/> / <see cref="HttpValidationError"/>.
/// </summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client went away; nothing to send.
        }
        catch (Exception error)
        {
            if (context.Response.HasStarted)
            {
                logger.LogError(error, "Unhandled exception after the response started");
                throw;
            }

            Log(error);

            // Keep headers added earlier in the pipeline (CORS); only the status and body are replaced.
            await ErrorResponseWriter.WriteAsync(context, error);
        }
    }

    private void Log(Exception error)
    {
        switch (error)
        {
            case HttpException { Status: < 500 } or HttpValidationError or MemberNotFoundError:
                logger.LogWarning("Request failed: {Message}", error.Message);
                break;
            default:
                logger.LogError(error, "Request failed: {Message}", error.Message);
                break;
        }
    }
}
