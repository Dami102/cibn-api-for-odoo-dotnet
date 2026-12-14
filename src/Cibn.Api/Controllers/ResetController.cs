using Cibn.Api.Configuration;
using Cibn.Api.Infrastructure.Mail;
using Cibn.Api.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Cibn.Api.Controllers;

/// <summary>Encryption key management.</summary>
[ApiController]
[Route("api/reset")]
public class ResetController(IKeyService keys, IEmailService email, IOptions<MailOptions> mailOptions) : ControllerBase
{
    /// <summary>Reset encryption keys.</summary>
    /// <remarks>
    /// Generates a new AES secret and IV, saves them locally and on the FTP server, and emails them to <c>MAIL_TO</c>.
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<Dtos.Responses.ErrorResponseDto>(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> ResetKeys(CancellationToken cancellationToken)
    {
        var newKeys = await keys.RegenerateKeysAsync(cancellationToken);
        await email.SendKeyEmailAsync(mailOptions.Value.To, newKeys, cancellationToken: cancellationToken);

        return Ok(new { message = "Keys reset link sent to email" });
    }
}
