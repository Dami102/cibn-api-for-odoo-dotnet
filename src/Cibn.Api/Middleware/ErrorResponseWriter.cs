using System.Text.Json;
using Cibn.Api.Exceptions;
using Cibn.Api.Infrastructure.Json;

namespace Cibn.Api.Middleware;

/// <summary>
/// Turns an exception into the HTTP response the original API produced (<c>errorHandling()</c>):
/// <list type="bullet">
/// <item><see cref="HttpException"/> → its status with <c>{ statusCode, message, details? }</c>.</item>
/// <item>anything else → 500 with <c>{ statusCode: 500, message }</c>.</item>
/// </list>
/// </summary>
public static class ErrorResponseWriter
{
    public static async Task WriteAsync(HttpContext context, Exception error)
    {
        switch (error)
        {
            case HttpException http:
                await WriteJsonAsync(context, http.Status, http.ToErrorResponseDto());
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

    private static async Task WriteJsonAsync<T>(HttpContext context, int status, T body)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(JsonSerializer.Serialize(body, CibnJson.Api), context.RequestAborted);
    }
}
