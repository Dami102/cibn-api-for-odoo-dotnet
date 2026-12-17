using Cibn.Api.Dtos.Responses;

namespace Cibn.Api.Exceptions;

/// <summary>
/// A plain API error. Rendered as <c>{ "statusCode": ..., "message": ..., "details": ... }</c>.
/// </summary>
public class HttpException : Exception
{
    public int Status { get; }
    public object? Details { get; }

    public HttpException(string message, int status, object? details = null) : base(message)
    {
        Status = status;
        Details = details;
    }

    public ErrorResponseDto ToErrorResponseDto() => new(Status, Message, Details);
}
