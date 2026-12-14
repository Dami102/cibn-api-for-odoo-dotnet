using System.Globalization;
using System.Text.Json;
using Cibn.Api.Configuration;
using Cibn.Api.Infrastructure;
using Cibn.Api.Security;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cibn.Api.Tests;

/// <summary>
/// The AES / signature / HMAC scheme is shared with an external party (the eBills side), so these tests pin the .NET
/// output to values produced by the original Node code (see <see cref="NodeVectors"/>).
/// </summary>
public sealed class KeyServiceTests : IDisposable
{
    private const string RemotePath = "/httpdocs/api/ebills/keys.json";
    private readonly string _keyFile = Path.Combine(Path.GetTempPath(), $"cibn-keys-{Guid.NewGuid():N}.json");
    private readonly FakeRemoteFileService _ftp = new();
    private readonly FixedTimeProvider _time = new(DateTimeOffset.Parse("2025-11-17T23:59:59Z"));

    public void Dispose()
    {
        if (File.Exists(_keyFile)) File.Delete(_keyFile);
    }

    private KeyService CreateService() => new(
        Options.Create(new KeyStoreOptions { FilePath = _keyFile }),
        Options.Create(new FtpOptions { KeysFilePath = RemotePath }),
        _ftp,
        _time,
        NullLogger<KeyService>.Instance);

    private void UseNodeKeys() =>
        File.WriteAllText(_keyFile, $$"""{ "AES_SECRET": "{{NodeVectors.AesSecret}}", "AES_IV": "{{NodeVectors.AesIv}}" }""");

    [Fact]
    public async Task Encrypt_matches_the_node_implementation_byte_for_byte()
    {
        UseNodeKeys();
        var keys = CreateService();

        Assert.Equal(NodeVectors.Cipher1, await keys.EncryptAsync(NodeVectors.Plain1));
        Assert.Equal(NodeVectors.Cipher2, await keys.EncryptAsync(NodeVectors.Plain2)); // non-ASCII, '<', '&', '+'
    }

    [Fact]
    public async Task Decrypt_reads_what_node_encrypted()
    {
        UseNodeKeys();
        var keys = CreateService();

        Assert.Equal(NodeVectors.Plain1, await keys.DecryptAsync(NodeVectors.Cipher1));
        Assert.Equal(NodeVectors.Plain2, await keys.DecryptAsync(NodeVectors.Cipher2));
    }

    [Fact]
    public async Task Decrypt_accepts_uppercase_hex_and_surrounding_whitespace()
    {
        UseNodeKeys();
        var keys = CreateService();

        Assert.Equal(NodeVectors.Plain1, await keys.DecryptAsync($"  {NodeVectors.Cipher1.ToUpperInvariant()}\n"));
    }

    [Fact]
    public async Task Signature_matches_node_for_the_same_utc_day_and_rolls_over_at_midnight()
    {
        UseNodeKeys();
        var keys = CreateService();

        Assert.Equal(NodeVectors.Signature, await keys.GenerateSignatureAsync());

        _time.Now = _time.Now.AddSeconds(2); // 2025-11-18 00:00:01 UTC
        Assert.NotEqual(NodeVectors.Signature, await keys.GenerateSignatureAsync());
    }

    [Theory]
    [InlineData("th-TH")] // Buddhist calendar: 2025 would become 2568 if the machine's culture leaked into the date text
    [InlineData("ar-SA")] // Umm al-Qura calendar
    [InlineData("fa-IR")] // Persian calendar
    public async Task The_daily_signature_does_not_depend_on_the_machines_culture(string culture)
    {
        UseNodeKeys();
        var keys = CreateService();
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);

            Assert.Equal(NodeVectors.Signature, await keys.GenerateSignatureAsync());
            Assert.Matches(@"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z$", IsoDates.NowIso());
            Assert.Matches(@"^\d{4}-\d\d-\d\d$", IsoDates.Today());
            Assert.Equal("20251117", IsoDates.CompactDate(DateTimeOffset.Parse("2025-11-17T23:59:59Z", CultureInfo.InvariantCulture)));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public async Task Hmac_matches_node()
    {
        UseNodeKeys();
        var keys = CreateService();

        Assert.Equal(NodeVectors.Hmac, await keys.GenerateHmacSignatureAsync(NodeVectors.HmacData));
    }

    [Fact]
    public async Task Local_key_file_is_used_without_touching_ftp()
    {
        UseNodeKeys();

        await CreateService().EncryptAsync("x");

        Assert.Equal(0, _ftp.Reads);
        Assert.Empty(_ftp.Writes);
    }

    [Fact]
    public async Task Key_file_with_a_byte_order_mark_is_accepted()
    {
        File.WriteAllText(_keyFile, "﻿" + $$"""{"AES_SECRET":"{{NodeVectors.AesSecret}}","AES_IV":"{{NodeVectors.AesIv}}"}""");

        Assert.Equal(NodeVectors.Cipher1, await CreateService().EncryptAsync(NodeVectors.Plain1));
    }

    [Fact]
    public async Task Missing_local_file_is_fetched_from_ftp_and_cached_locally()
    {
        _ftp.Files[RemotePath] = $$"""{ "AES_SECRET": "{{NodeVectors.AesSecret}}", "AES_IV": "{{NodeVectors.AesIv}}" }""";

        var encrypted = await CreateService().EncryptAsync(NodeVectors.Plain1);

        Assert.Equal(NodeVectors.Cipher1, encrypted);
        Assert.True(File.Exists(_keyFile));
        Assert.Empty(_ftp.Writes); // read-only: the FTP copy is not rewritten
    }

    [Fact]
    public async Task Missing_local_file_and_empty_ftp_file_generates_and_publishes_a_new_key_set()
    {
        _ftp.Files[RemotePath] = "";

        var keys = await CreateService().LoadOrCreateKeysAsync();

        AssertValidKeySet(keys);
        var (path, content) = Assert.Single(_ftp.Writes);
        Assert.Equal(RemotePath, path);
        Assert.Equal(File.ReadAllText(_keyFile), content); // the same document is stored locally and remotely
        var saved = JsonSerializer.Deserialize<Dictionary<string, string>>(content)!;
        Assert.Equal(keys.AesSecret, saved["AES_SECRET"]);
        Assert.Equal(keys.AesIv, saved["AES_IV"]);
    }

    [Fact]
    public async Task Ftp_read_failure_is_propagated_and_never_replaces_the_remote_keys()
    {
        // No file on the fake FTP server => ReadFileAsync throws, like a real 550 would.
        await Assert.ThrowsAsync<IOException>(() => CreateService().LoadOrCreateKeysAsync());

        Assert.Empty(_ftp.Writes);
        Assert.False(File.Exists(_keyFile));
    }

    [Fact]
    public async Task Regenerate_replaces_the_keys_locally_and_on_ftp()
    {
        UseNodeKeys();
        var service = CreateService();

        var regenerated = await service.RegenerateKeysAsync();

        AssertValidKeySet(regenerated);
        Assert.NotEqual(NodeVectors.AesSecret, regenerated.AesSecret);
        Assert.Single(_ftp.Writes);
        Assert.Equal(regenerated.AesSecret, (await service.LoadOrCreateKeysAsync()).AesSecret);
    }

    [Fact]
    public async Task Key_file_is_written_like_json_stringify_with_two_space_indent()
    {
        _ftp.Files[RemotePath] = "";
        var keys = await CreateService().LoadOrCreateKeysAsync();

        var expected = $"{{\n  \"AES_SECRET\": \"{keys.AesSecret}\",\n  \"AES_IV\": \"{keys.AesIv}\"\n}}";
        Assert.Equal(expected, File.ReadAllText(_keyFile));
    }

    [Fact]
    public async Task Key_file_missing_a_field_is_rejected()
    {
        File.WriteAllText(_keyFile, """{ "AES_SECRET": "AbCdEfGhIjKlMnOp" }""");

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().LoadOrCreateKeysAsync());
    }

    private static void AssertValidKeySet(KeySet keys)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789=";
        Assert.Equal(16, keys.AesSecret.Length);
        Assert.Equal(16, keys.AesIv.Length);
        Assert.All(keys.AesSecret + keys.AesIv, c => Assert.Contains(c, alphabet));
        Assert.NotEqual(keys.AesSecret, keys.AesIv);
    }
}
