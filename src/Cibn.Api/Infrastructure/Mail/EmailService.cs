using Cibn.Api.Configuration;
using Cibn.Api.Security;
using MailKit; // SendAsync(MimeMessage, ...) is an extension method in this namespace
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Cibn.Api.Infrastructure.Mail;

public interface IEmailService
{
    /// <summary>Emails a newly generated key set (IV and secret) to <paramref name="to"/>.</summary>
    Task SendKeyEmailAsync(string to, KeySet keys, string? recipientName = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// SMTP delivery via MailKit. Behaves like the original nodemailer transport: STARTTLS when the server offers it
/// (implicit TLS on port 465) and, as before, a server certificate that does not validate is still accepted.
/// </summary>
public sealed class EmailService(IOptions<MailOptions> options, ILogger<EmailService> logger) : IEmailService
{
    public async Task SendKeyEmailAsync(
        string to,
        KeySet keys,
        string? recipientName = null,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;

        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(settings.From));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = "New Encryption Keys Generated";
        message.Body = new BodyBuilder
        {
            HtmlBody = EmailTemplates.GenerateKeyEmail(recipientName ?? "there", keys.AesIv, keys.AesSecret),
        }.ToMessageBody();

        using var client = new SmtpClient
        {
            // Mirrors nodemailer's `tls: { rejectUnauthorized: false }`.
            ServerCertificateValidationCallback = (_, _, _, _) => true,
        };

        var security = settings.Port == 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTlsWhenAvailable;

        await client.ConnectAsync(settings.Host, settings.Port, security, cancellationToken);

        if (!string.IsNullOrEmpty(settings.User))
        {
            await client.AuthenticateAsync(settings.User, settings.Password, cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);

        logger.LogInformation("Keys sent to {Recipient}", to);
    }
}
