using System.Text.Json;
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

/// <summary>
/// An error raised by the eBills integration endpoints (validate / notification).
/// Unlike <see cref="HttpException"/>, the response body is an AES-encrypted payload.
/// </summary>
public class HttpValidationError : Exception
{
    public int Status { get; }
    public IReadOnlyList<string> Errors { get; }
    public double? Amount { get; }
    public IReadOnlyDictionary<string, JsonElement>? Params { get; }

    public HttpValidationError(
        int status,
        string message,
        IEnumerable<string>? errors = null,
        double? amount = null,
        IReadOnlyDictionary<string, JsonElement>? parameters = null) : base(message)
    {
        Status = status;
        var list = errors?.ToList() ?? [];
        Errors = list.Count > 0 ? list : [message];
        Amount = amount;
        Params = parameters;
    }
}

/// <summary>Rendered as an encrypted <c>{ respCode, message }</c> body with HTTP 404.</summary>
public class MemberNotFoundError : Exception
{
    public string RespCode { get; } = "01";

    public MemberNotFoundError() : base("Invalid Member ID")
    {
    }
}
