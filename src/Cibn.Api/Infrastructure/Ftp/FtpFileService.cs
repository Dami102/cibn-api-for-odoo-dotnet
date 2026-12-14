using System.Text;
using Cibn.Api.Configuration;
using FluentFTP;
using Microsoft.Extensions.Options;

namespace Cibn.Api.Infrastructure.Ftp;

/// <summary>Reads and writes small text files on a remote server (used for the shared AES key file).</summary>
public interface IRemoteFileService
{
    Task<string> ReadFileAsync(string remotePath, CancellationToken cancellationToken = default);
    Task WriteFileAsync(string remotePath, string content, CancellationToken cancellationToken = default);
}

/// <summary>
/// Plain (non-TLS) FTP, matching the original <c>basic-ftp</c> configuration (<c>secure: false</c>).
/// A new connection is opened for every operation, as before.
/// </summary>
public sealed class FtpFileService(IOptions<FtpOptions> options, ILogger<FtpFileService> logger) : IRemoteFileService
{
    public async Task<string> ReadFileAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var client = await ConnectAsync(cancellationToken);
            var bytes = await client.DownloadBytes(remotePath, cancellationToken);
            if (bytes is null)
            {
                throw new IOException($"Could not download '{remotePath}' from the FTP server.");
            }

            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error reading file {RemotePath} over FTP", remotePath);
            throw;
        }
    }

    public async Task WriteFileAsync(string remotePath, string content, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var client = await ConnectAsync(cancellationToken);
            var status = await client.UploadBytes(
                Encoding.UTF8.GetBytes(content),
                remotePath,
                FtpRemoteExists.Overwrite,
                createRemoteDir: false,
                progress: null,
                token: cancellationToken);

            if (status == FtpStatus.Failed)
            {
                throw new IOException($"Could not upload '{remotePath}' to the FTP server.");
            }

            logger.LogInformation("File {RemotePath} edited successfully over FTP", remotePath);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error editing file {RemotePath} over FTP", remotePath);
            throw;
        }
    }

    private async Task<AsyncFtpClient> ConnectAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var client = new AsyncFtpClient(settings.Host, settings.User, settings.Password, settings.Port);
        client.Config.EncryptionMode = FtpEncryptionMode.None;

        try
        {
            await client.Connect(cancellationToken);
            logger.LogInformation("Connected to FTP server");
            return client;
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }
}
