using System.Text.Json;
using Cibn.Api.Dtos;
using Cibn.Api.Exceptions;
using Cibn.Api.Filters;
using Cibn.Api.Infrastructure.Json;
using Cibn.Api.Security;
using Microsoft.AspNetCore.Mvc;

namespace Cibn.Api.Controllers;

/// <summary>eBills payment notification.</summary>
[ApiController]
[Route("api/notification")]
public class NotificationController(IKeyService keys, ILogger<NotificationController> logger) : ControllerBase
{
    /// <summary>Send Notification.</summary>
    /// <remarks>
    /// Accepts the AES-encrypted notification payload in the <c>hash</c> header (hex), and requires the
    /// <c>Authorization</c> (base64 biller name) and <c>signature</c> headers. The response body is the encrypted result.
    /// </remarks>
    [HttpPost]
    [ServiceFilter<SignatureValidationFilter>]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType<string>(StatusCodes.Status400BadRequest, "text/html")]
    [ProducesResponseType<string>(StatusCodes.Status500InternalServerError, "text/html")]
    public async Task<IActionResult> SendNotification(CancellationToken cancellationToken)
    {
        var encryptedBody = Request.Headers["hash"].ToString();
        if (string.IsNullOrEmpty(encryptedBody))
        {
            throw new HttpValidationError(400, "No data received", ["Data not sent"]);
        }

        var decrypted = await keys.DecryptAsync(encryptedBody, cancellationToken);
        var notification = JsonSerializer.Deserialize<NotificationPayload>(decrypted, CibnJson.Payload)
                           ?? throw new InvalidOperationException("The decrypted notification is empty.");
        logger.LogDebug(
            "Notification received for reference {ReferenceNumber}",
            notification.Params?.ReferenceNumber);

        var response = new NotificationResponsePayload { Message = "Success", HasError = false, ErrorMessages = [] };
        var encrypted = await keys.EncryptAsync(JsonSerializer.Serialize(response, CibnJson.Payload), cancellationToken);

        return new ContentResult { StatusCode = 200, Content = encrypted, ContentType = "text/html; charset=utf-8" };
    }
}
