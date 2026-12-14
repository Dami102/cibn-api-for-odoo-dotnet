using System.Text.Json;
using Cibn.Api.Exceptions;
using Cibn.Api.Infrastructure.Json;
using Cibn.Api.Security;

namespace Cibn.Api.Middleware;

/// <summary>
/// Turns an exception into the HTTP response the original API produced (<c>errorHandling()</c>):
/// <list type="bullet">
/// <item><see cref="HttpException"/> → its status with <c>{ statusCode, message, details? }</c>.</item>
/// <item><see cref="HttpValidationError"/> → its status with an AES-encrypted body (eBills endpoints).</item>
/// <item><see cref="MemberNotFoundError"/> → 404 with an AES-encrypted <c>{ respCode, message }</c> body.</item>
/// <item>anything else → 500 with <c>{ statusCode: 500, message }</c>.</item>
/// </list>
/// </summary>
public static class ErrorResponseWriter
{
    private const string EncryptedContentType = "text/html; charset=utf-8";

    public static async Task WriteAsync(HttpContext context, Exception error)
    {
        switch (error)
        {
            case HttpException http:
                await WriteJsonAsync(context, http.Status, http.ToErrorResponseDto());
                break;

            case HttpValidationError validation:
                await WriteEncryptedAsync(context, validation.Status, BuildValidationBody(validation));
                break;

            case MemberNotFoundError notFound:
                await WriteEncryptedAsync(
                    context,
                    StatusCodes.Status404NotFound,
                    new Dictionary<string, object?> { ["respCode"] = notFound.RespCode, ["message"] = notFound.Message });
                break;

            case BadHttpRequestException badRequest:
                await WriteJsonAsync(context, badRequest.StatusCode, new { statusCode = badRequest.StatusCode, message = badRequest.Message });
                break;

            default:
                await WriteJsonAsync(
                    context,
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        statusCode = StatusCodes.Status500InternalServerError,
                        message = string.IsNullOrEmpty(error.Message) ? "Internal Server Error" : error.Message,
                    });
                break;
        }
    }

    /// <summary>
    /// Body of an encrypted validation error. Note <c>HasError</c> is <c>false</c> even for errors; that is what the
    /// original API sent, and the eBills side keys off the HTTP status, so it is preserved.
    /// </summary>
    private static Dictionary<string, object?> BuildValidationBody(HttpValidationError error)
    {
        var body = new Dictionary<string, object?>
        {
            ["HasError"] = false,
            ["Message"] = error.Message,
            ["ErrorMessages"] = error.Errors,
            ["Amount"] = error.Amount,
        };

        if (error.Params is not null)
        {
            body["Params"] = error.Params; // omitted entirely when absent, like an undefined JS property
        }

        return body;
    }

    private static async Task WriteEncryptedAsync(HttpContext context, int status, Dictionary<string, object?> body)
    {
        string encrypted;
        try
        {
            var keys = context.RequestServices.GetRequiredService<IKeyService>();
            encrypted = await keys.EncryptAsync(JsonSerializer.Serialize(body, CibnJson.Payload), context.RequestAborted);
        }
        catch (Exception ex)
        {
            await WriteJsonAsync(
                context,
                StatusCodes.Status500InternalServerError,
                new { message = "Encryption failed", error = ex.Message });
            return;
        }

        context.Response.StatusCode = status;
        context.Response.ContentType = EncryptedContentType;
        await context.Response.WriteAsync(encrypted, context.RequestAborted);
    }

    private static async Task WriteJsonAsync<T>(HttpContext context, int status, T body)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(JsonSerializer.Serialize(body, CibnJson.Api), context.RequestAborted);
    }
}
