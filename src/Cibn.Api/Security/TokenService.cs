using System.Globalization;
using System.Text;
using Cibn.Api.Configuration;
using Cibn.Api.Entities;
using Cibn.Api.Exceptions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Cibn.Api.Security;

public interface ITokenService
{
    /// <summary>Signs a 1 hour access token carrying <c>id</c>, <c>email</c> and <c>title</c>.</summary>
    string SignAccessToken(Member member);

    /// <summary>Signs a 7 day refresh token carrying <c>id</c>, <c>email</c> and <c>title</c>.</summary>
    string SignRefreshToken(Member member);

    /// <summary>
    /// Validates a refresh token's signature and lifetime and returns the member id it was issued for.
    /// Throws <see cref="HttpException"/> (401) when the token is not valid.
    /// </summary>
    Task<long> ReadRefreshTokenMemberIdAsync(string refreshToken);
}

/// <summary>
/// HS256 JSON Web Tokens with the same claims as the original <c>jsonwebtoken</c> implementation
/// (<c>{ id, email, title, iat, exp }</c>), so tokens issued by either API verify in the other when they share secrets.
/// </summary>
public sealed class TokenService(IOptions<JwtOptions> options) : ITokenService
{
    private static readonly JsonWebTokenHandler Handler = new();

    public string SignAccessToken(Member member) =>
        Sign(member, options.Value.Secret, options.Value.AccessTokenLifetime, "JWT_SECRET");

    public string SignRefreshToken(Member member) =>
        Sign(member, options.Value.RefreshSecret, options.Value.RefreshTokenLifetime, "REFRESH_TOKEN_SECRET");

    public async Task<long> ReadRefreshTokenMemberIdAsync(string refreshToken)
    {
        var secret = Require(options.Value.RefreshSecret, "REFRESH_TOKEN_SECRET");

        var result = await Handler.ValidateTokenAsync(refreshToken, new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = KeyFor(secret),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        });

        if (!result.IsValid)
        {
            throw new HttpException(DescribeFailure(result.Exception), 401);
        }

        var id = result.ClaimsIdentity.FindFirst("id")?.Value;
        if (!long.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var memberId))
        {
            throw new HttpException("invalid token", 401);
        }

        return memberId;
    }

    /// <summary>Maps validation failures onto the messages the original API surfaced.</summary>
    public static string DescribeFailure(Exception? exception) => exception switch
    {
        SecurityTokenExpiredException => "jwt expired",
        SecurityTokenInvalidSignatureException => "invalid signature",
        SecurityTokenMalformedException or ArgumentException => "jwt malformed",
        _ => "invalid token",
    };

    private static string Sign(Member member, string secret, TimeSpan lifetime, string settingName)
    {
        Require(secret, settingName);

        var now = DateTime.UtcNow;
        var claims = new Dictionary<string, object>
        {
            ["id"] = member.MemberId,
            ["email"] = member.Email,
        };

        if (member.Title is not null)
        {
            claims["title"] = member.Title;
        }

        return Handler.CreateToken(new SecurityTokenDescriptor
        {
            Claims = claims,
            IssuedAt = now,
            Expires = now.Add(lifetime),
            SigningCredentials = new SigningCredentials(KeyFor(secret), SecurityAlgorithms.HmacSha256),
        });
    }

    private static SymmetricSecurityKey KeyFor(string secret) => new(Encoding.UTF8.GetBytes(secret));

    private static string Require(string value, string settingName) =>
        string.IsNullOrEmpty(value)
            ? throw new HttpException($"{settingName} is not configured", 500)
            : value;
}
