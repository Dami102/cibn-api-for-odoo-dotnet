using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cibn.Api.Configuration;
using Cibn.Api.Infrastructure;
using Cibn.Api.Infrastructure.Ftp;
using Cibn.Api.Infrastructure.Json;
using Microsoft.Extensions.Options;

namespace Cibn.Api.Security;

/// <summary>The AES-128 secret and IV shared with the eBills side. Each is a 16 character string used as raw UTF-8 bytes.</summary>
public sealed class KeySet
{
    [JsonPropertyName("AES_SECRET")] public string AesSecret { get; set; } = string.Empty;
    [JsonPropertyName("AES_IV")] public string AesIv { get; set; } = string.Empty;
}

public interface IKeyService
{
    Task<KeySet> LoadOrCreateKeysAsync(CancellationToken cancellationToken = default);
    Task<KeySet> RegenerateKeysAsync(CancellationToken cancellationToken = default);

    /// <summary>AES-128-CBC / PKCS7, returned as lowercase hex.</summary>
    Task<string> EncryptAsync(string data, CancellationToken cancellationToken = default);

    /// <summary>Reverse of <see cref="EncryptAsync"/>: hex in, UTF-8 text out.</summary>
    Task<string> DecryptAsync(string encryptedHex, CancellationToken cancellationToken = default);

    /// <summary>SHA-256 of <c>yyyyMMdd (UTC) + AES_SECRET</c>, lowercase hex. Changes every UTC day.</summary>
    Task<string> GenerateSignatureAsync(CancellationToken cancellationToken = default);

    /// <summary>HMAC-SHA256 of <paramref name="data"/> keyed with <c>AES_SECRET</c>, lowercase hex.</summary>
    Task<string> GenerateHmacSignatureAsync(string data, CancellationToken cancellationToken = default);
}

/// <summary>
/// Owns the AES key set. The key set is cached in a local file; if that file is missing it is fetched from the FTP
/// server (and, if the FTP copy is empty, a fresh set is generated and uploaded). This is the behaviour of the
/// original <c>keys.utils.ts</c>.
/// </summary>
public sealed class KeyService(
    IOptions<KeyStoreOptions> keyStoreOptions,
    IOptions<FtpOptions> ftpOptions,
    IRemoteFileService remoteFiles,
    TimeProvider timeProvider,
    ILogger<KeyService> logger) : IKeyService
{
    private const string KeyAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789=";
    private const int KeyLength = 16; // 128 bits

    private readonly SemaphoreSlim _creationLock = new(1, 1);
    private string LocalPath => keyStoreOptions.Value.FilePath;
    private string RemotePath => ftpOptions.Value.KeysFilePath;

    public async Task<KeySet> LoadOrCreateKeysAsync(CancellationToken cancellationToken = default)
    {
        if (File.Exists(LocalPath))
        {
            return Parse(await File.ReadAllTextAsync(LocalPath, cancellationToken));
        }

        // Serialise first-time creation so concurrent requests don't each generate (and upload) a different key set.
        await _creationLock.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(LocalPath))
            {
                return Parse(await File.ReadAllTextAsync(LocalPath, cancellationToken));
            }

            var data = await remoteFiles.ReadFileAsync(RemotePath, cancellationToken);
            if (string.IsNullOrEmpty(data))
            {
                var newKeys = Generate();
                SaveLocal(newKeys);
                await remoteFiles.WriteFileAsync(RemotePath, Serialize(newKeys), cancellationToken);
                logger.LogInformation("Keys file created and saved to FTP");
                return newKeys;
            }

            var keys = Parse(data);
            SaveLocal(keys); // keep a local copy
            return keys;
        }
        finally
        {
            _creationLock.Release();
        }
    }

    public async Task<KeySet> RegenerateKeysAsync(CancellationToken cancellationToken = default)
    {
        var newKeys = Generate();
        SaveLocal(newKeys);
        await remoteFiles.WriteFileAsync(RemotePath, Serialize(newKeys), cancellationToken);
        logger.LogInformation("Keys regenerated and saved");
        return newKeys;
    }

    public async Task<string> EncryptAsync(string data, CancellationToken cancellationToken = default)
    {
        var keys = await LoadOrCreateKeysAsync(cancellationToken);
        using var aes = CreateAes(keys);
        var cipher = aes.EncryptCbc(Encoding.UTF8.GetBytes(data), aes.IV, PaddingMode.PKCS7);
        return Convert.ToHexStringLower(cipher);
    }

    public async Task<string> DecryptAsync(string encryptedHex, CancellationToken cancellationToken = default)
    {
        var keys = await LoadOrCreateKeysAsync(cancellationToken);
        using var aes = CreateAes(keys);
        var plain = aes.DecryptCbc(Convert.FromHexString(encryptedHex.Trim()), aes.IV, PaddingMode.PKCS7);
        return Encoding.UTF8.GetString(plain);
    }

    public async Task<string> GenerateSignatureAsync(CancellationToken cancellationToken = default)
    {
        var keys = await LoadOrCreateKeysAsync(cancellationToken);
        var yyyymmdd = IsoDates.CompactDate(timeProvider.GetUtcNow());
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(yyyymmdd + keys.AesSecret)));
    }

    public async Task<string> GenerateHmacSignatureAsync(string data, CancellationToken cancellationToken = default)
    {
        var keys = await LoadOrCreateKeysAsync(cancellationToken);
        return Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(keys.AesSecret), Encoding.UTF8.GetBytes(data)));
    }

    private static Aes CreateAes(KeySet keys)
    {
        var aes = Aes.Create();
        aes.Key = Encoding.UTF8.GetBytes(keys.AesSecret);
        aes.IV = Encoding.UTF8.GetBytes(keys.AesIv);
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        return aes;
    }

    private static KeySet Generate() => new()
    {
        AesSecret = RandomNumberGenerator.GetString(KeyAlphabet, KeyLength),
        AesIv = RandomNumberGenerator.GetString(KeyAlphabet, KeyLength),
    };

    private static string Serialize(KeySet keys) => JsonSerializer.Serialize(keys, CibnJson.PayloadIndented);

    private static KeySet Parse(string json)
    {
        var keys = JsonSerializer.Deserialize<KeySet>(json.TrimStart('﻿'), CibnJson.Payload);
        if (keys is null || string.IsNullOrEmpty(keys.AesSecret) || string.IsNullOrEmpty(keys.AesIv))
        {
            throw new InvalidOperationException("The keys file must contain both AES_SECRET and AES_IV.");
        }

        return keys;
    }

    private void SaveLocal(KeySet keys)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(LocalPath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // Write-then-move so a concurrent reader never sees a half-written file.
        var temporary = $"{LocalPath}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(temporary, Serialize(keys));
        File.Move(temporary, LocalPath, overwrite: true);
    }
}
