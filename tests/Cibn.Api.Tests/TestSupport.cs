using System.Runtime.CompilerServices;
using Cibn.Api.Infrastructure.Ftp;
using Cibn.Api.Infrastructure.Mail;
using Cibn.Api.Security;

namespace Cibn.Api.Tests;

internal static class TestEnvironment
{
    /// <summary>
    /// Runs before any test. The "Testing" environment makes the app skip loading a developer's real .env file,
    /// so tests can never pick up real database, FTP or SMTP settings.
    /// </summary>
    [ModuleInitializer]
    internal static void Initialize()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Testing");
    }
}

/// <summary>An in-memory stand-in for the FTP server that holds the shared key file.</summary>
public sealed class FakeRemoteFileService : IRemoteFileService
{
    public Dictionary<string, string> Files { get; } = new();
    public List<(string Path, string Content)> Writes { get; } = [];
    public int Reads { get; private set; }

    public Task<string> ReadFileAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        Reads++;
        return Files.TryGetValue(remotePath, out var content)
            ? Task.FromResult(content)
            : throw new IOException($"550 {remotePath}: No such file or directory");
    }

    public Task WriteFileAsync(string remotePath, string content, CancellationToken cancellationToken = default)
    {
        Files[remotePath] = content;
        Writes.Add((remotePath, content));
        return Task.CompletedTask;
    }
}

/// <summary>Captures key emails instead of talking to an SMTP server.</summary>
public sealed class FakeEmailService : IEmailService
{
    public List<(string To, KeySet Keys)> Sent { get; } = [];

    public Task SendKeyEmailAsync(string to, KeySet keys, string? recipientName = null, CancellationToken cancellationToken = default)
    {
        Sent.Add((to, keys));
        return Task.CompletedTask;
    }
}

public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}
