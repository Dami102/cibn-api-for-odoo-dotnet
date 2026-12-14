using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cibn.Api.Configuration;
using Cibn.Api.Entities;
using Cibn.Api.Exceptions;
using Cibn.Api.Security;
using Microsoft.Extensions.Options;

namespace Cibn.Api.Tests;

public sealed class PasswordHasherTests
{
    [Fact]
    public void Verifies_a_hash_created_by_bcryptjs()
    {
        Assert.True(PasswordHasher.Verify(NodeVectors.BcryptPassword, NodeVectors.BcryptHash));
        Assert.False(PasswordHasher.Verify("password124", NodeVectors.BcryptHash));
    }

    [Fact]
    public void Creates_standard_cost_10_bcrypt_hashes_that_it_can_verify()
    {
        var hash = PasswordHasher.Hash("s3cret!");

        Assert.Matches(@"^\$2[aby]\$10\$.{53}$", hash);
        Assert.True(PasswordHasher.Verify("s3cret!", hash));
        Assert.False(PasswordHasher.Verify("s3cret", hash));
    }

    [Fact]
    public void A_malformed_stored_hash_is_simply_not_a_match()
    {
        Assert.False(PasswordHasher.Verify("anything", "not-a-bcrypt-hash"));
        Assert.False(PasswordHasher.Verify("anything", ""));
    }

    /// <summary>
    /// The original stores a bcrypt hash of the (long) refresh-token JWT, and bcrypt only reads the first 72 bytes.
    /// What matters for the port: a hash made by bcryptjs for such a token must verify the same token here, and
    /// hashing a token longer than 72 bytes must not throw.
    /// </summary>
    [Fact]
    public void Long_refresh_tokens_hash_and_verify_like_bcryptjs()
    {
        Assert.True(NodeVectors.TruncatedCompareInNode); // documents the behaviour being matched
        Assert.True(PasswordHasher.Verify(NodeVectors.LongToken, NodeVectors.LongHash));

        var ownHash = PasswordHasher.Hash(NodeVectors.LongToken);
        Assert.True(PasswordHasher.Verify(NodeVectors.LongToken, ownHash));
    }

    [Fact]
    public void Long_tokens_are_compared_on_their_first_72_bytes_exactly_like_bcryptjs()
    {
        // bcryptjs said "match" for a token that differs only after byte 72 (NodeVectors.TruncatedCompareInNode).
        Assert.Equal(
            NodeVectors.TruncatedCompareInNode,
            PasswordHasher.Verify(NodeVectors.LongTokenTail, NodeVectors.LongHash));
    }
}

public sealed class TokenServiceTests
{
    private static readonly Member Member = new() { MemberId = 42, Email = "a@b.c", Title = "Mr" };

    private static TokenService Create(string secret = NodeVectors.JwtSecret, string refreshSecret = NodeVectors.JwtSecret) =>
        new(Options.Create(new JwtOptions { Secret = secret, RefreshSecret = refreshSecret }));

    [Fact]
    public async Task Accepts_a_refresh_token_signed_by_jsonwebtoken()
    {
        Assert.Equal(42, await Create().ReadRefreshTokenMemberIdAsync(NodeVectors.JwtValid));
    }

    [Fact]
    public async Task Rejects_expired_tampered_and_garbage_tokens_with_401()
    {
        var service = Create();

        var expired = await Assert.ThrowsAsync<HttpException>(() => service.ReadRefreshTokenMemberIdAsync(NodeVectors.JwtExpired));
        Assert.Equal((401, "jwt expired"), (expired.Status, expired.Message));

        var tampered = await Assert.ThrowsAsync<HttpException>(() => service.ReadRefreshTokenMemberIdAsync(NodeVectors.JwtTampered));
        Assert.Equal((401, "invalid signature"), (tampered.Status, tampered.Message));

        var garbage = await Assert.ThrowsAsync<HttpException>(() => service.ReadRefreshTokenMemberIdAsync("not.a.jwt"));
        Assert.Equal(401, garbage.Status);
    }

    [Fact]
    public async Task Rejects_a_token_signed_with_a_different_secret()
    {
        var other = Create(refreshSecret: "some-other-secret-that-is-long-enough-99");

        await Assert.ThrowsAsync<HttpException>(() => other.ReadRefreshTokenMemberIdAsync(NodeVectors.JwtValid));
    }

    [Fact]
    public async Task Issued_access_token_is_standard_hs256_with_the_original_claims_and_one_hour_lifetime()
    {
        var token = Create().SignAccessToken(Member);

        var (header, payload) = DecodeAndVerifyHs256(token, NodeVectors.JwtSecret);
        Assert.Equal("HS256", header.GetProperty("alg").GetString());
        Assert.Equal("JWT", header.GetProperty("typ").GetString());
        Assert.Equal(42, payload.GetProperty("id").GetInt64()); // a JSON number, like jsonwebtoken wrote it
        Assert.Equal("a@b.c", payload.GetProperty("email").GetString());
        Assert.Equal("Mr", payload.GetProperty("title").GetString());
        Assert.Equal(3600, payload.GetProperty("exp").GetInt64() - payload.GetProperty("iat").GetInt64());

        // ...and the refresh path of our own tokens round-trips.
        var refresh = Create().SignRefreshToken(Member);
        Assert.Equal(42, await Create().ReadRefreshTokenMemberIdAsync(refresh));
    }

    [Fact]
    public void Refresh_token_lifetime_is_seven_days()
    {
        var (_, payload) = DecodeAndVerifyHs256(Create().SignRefreshToken(Member), NodeVectors.JwtSecret);

        Assert.Equal(7 * 24 * 3600, payload.GetProperty("exp").GetInt64() - payload.GetProperty("iat").GetInt64());
    }

    [Fact]
    public void Signing_without_a_configured_secret_fails_clearly()
    {
        var error = Assert.Throws<HttpException>(() => Create(secret: "").SignAccessToken(Member));

        Assert.Equal(500, error.Status);
        Assert.Contains("JWT_SECRET", error.Message);
    }

    /// <summary>Independent HS256 verification (plain HMAC), so the test doesn't trust the library that produced the token.</summary>
    internal static (JsonElement Header, JsonElement Payload) DecodeAndVerifyHs256(string token, string secret)
    {
        var parts = token.Split('.');
        Assert.Equal(3, parts.Length);

        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{parts[0]}.{parts[1]}"));
        Assert.Equal(Base64Url(expected), parts[2]);

        return (
            JsonDocument.Parse(FromBase64Url(parts[0])).RootElement,
            JsonDocument.Parse(FromBase64Url(parts[1])).RootElement);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
        return Convert.FromBase64String(padded);
    }
}
