using System.Net;
using System.Net.Http.Json;
using Cibn.Api.Entities;
using Cibn.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Tests;

public sealed class AuthApiTests(CibnApiFactory factory) : ApiTestBase(factory)
{
    private const string Email = "john.doe@example.test";
    private const string Password = "password123";

    private Task SeedLoginMember(long id = 7) => Factory.SeedAsync(db => db.Members.Add(new Member
    {
        MemberId = id, Title = "Mr", Surname = "Doe", FirstName = "John", Email = Email,
        Password = PasswordHasher.Hash(Password),
    }));

    private async Task<(string Token, string RefreshToken)> Login()
    {
        var body = await JsonOf(await Client.PostAsJsonAsync("/api/auth/login", new { email = Email, password = Password }));
        return (body.GetProperty("token").GetString()!, body.GetProperty("refreshToken").GetString()!);
    }

    // ---- register ------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Register_creates_the_member_with_a_hashed_password_and_returns_201()
    {
        var response = await Client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "new@example.test", password = "s3cret!", title = "Ms", surname = "Ade", firstName = "Bola",
            mobile = "0801", category = "A", dob = "1990-05-06T00:00:00Z", state = "Lagos", applicantId = "APP1",
        });
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(["memberId", "email"], PropertyNames(body));
        Assert.Equal("new@example.test", body.GetProperty("email").GetString());

        var saved = await Factory.QueryAsync(db => db.Members.SingleAsync());
        Assert.Equal(body.GetProperty("memberId").GetInt64(), saved.MemberId);
        Assert.NotEqual("s3cret!", saved.Password);
        Assert.True(PasswordHasher.Verify("s3cret!", saved.Password));
        Assert.Equal("Ade", saved.Surname);
        Assert.Equal("APP1", saved.ApplicantId);
        Assert.Equal(new DateTime(1990, 5, 6, 0, 0, 0, DateTimeKind.Utc), saved.Dob);
        Assert.True(saved.AccountActive);
    }

    [Fact]
    public async Task Registering_an_email_twice_is_rejected_with_the_original_status_and_message()
    {
        await SeedLoginMember();

        var response = await Client.PostAsJsonAsync("/api/auth/register", new { email = Email, password = "x" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode); // 404, as the original returned
        Assert.Equal("{\"statusCode\":404,\"message\":\"Email is already in use\"}", await RawJson(response));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"email\":\"a@b.c\"}")]
    [InlineData("{\"password\":\"x\"}")]
    [InlineData("not json")]
    public async Task Register_and_login_without_credentials_are_400(string body)
    {
        foreach (var path in new[] { "/api/auth/register", "/api/auth/login" })
        {
            var response = await Client.PostAsync(path, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("Email and password are required", (await JsonOf(response)).GetProperty("message").GetString());
        }
    }

    // ---- login ---------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Login_returns_exactly_five_fields_and_a_token_that_works_on_protected_routes()
    {
        await SeedLoginMember();

        var response = await Client.PostAsJsonAsync("/api/auth/login", new { email = Email, password = Password });
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["memberId", "title", "email", "token", "refreshToken"], PropertyNames(body));
        Assert.Equal(7, body.GetProperty("memberId").GetInt64());
        Assert.Equal("Mr", body.GetProperty("title").GetString());

        var protectedCall = new HttpRequestMessage(HttpMethod.Get, "/api/members/7");
        protectedCall.Headers.TryAddWithoutValidation("Authorization", $"Bearer {body.GetProperty("token").GetString()}");
        Assert.Equal(HttpStatusCode.OK, (await Client.SendAsync(protectedCall)).StatusCode);
    }

    [Fact]
    public async Task Login_stores_only_a_hash_of_the_refresh_token_with_a_seven_day_expiry()
    {
        await SeedLoginMember();

        var (_, refreshToken) = await Login();

        var stored = await Factory.QueryAsync(db => db.RefreshTokens.SingleAsync());
        Assert.Equal(7, stored.MemberId);
        Assert.NotEqual(refreshToken, stored.Token);
        Assert.True(PasswordHasher.Verify(refreshToken, stored.Token));
        Assert.False(stored.Revoked);
        Assert.InRange(stored.ExpiresAt, DateTime.UtcNow.AddDays(7).AddMinutes(-1), DateTime.UtcNow.AddDays(7).AddMinutes(1));
    }

    [Fact]
    public async Task Logging_in_again_replaces_the_stored_refresh_token_instead_of_adding_one()
    {
        await SeedLoginMember();

        await Login();
        await Login();

        Assert.Equal(1, await Factory.QueryAsync(db => db.RefreshTokens.CountAsync()));
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_are_404_with_the_original_messages()
    {
        await SeedLoginMember();

        var wrongPassword = await Client.PostAsJsonAsync("/api/auth/login", new { email = Email, password = "nope" });
        Assert.Equal(HttpStatusCode.NotFound, wrongPassword.StatusCode);
        Assert.Equal("{\"statusCode\":404,\"message\":\"Incorrect Email or password\"}", await RawJson(wrongPassword));

        var unknown = await Client.PostAsJsonAsync("/api/auth/login", new { email = "ghost@example.test", password = "x" });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("{\"statusCode\":404,\"message\":\"Member with email doesnt exist\"}", await RawJson(unknown));
    }

    [Fact]
    public async Task A_password_hash_written_by_bcryptjs_can_log_in()
    {
        await Factory.SeedAsync(db => db.Members.Add(new Member
        {
            MemberId = 9, Email = "legacy@example.test", Password = NodeVectors.BcryptHash,
        }));

        var response = await Client.PostAsJsonAsync("/api/auth/login", new { email = "legacy@example.test", password = NodeVectors.BcryptPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---- refresh-token -------------------------------------------------------------------------------------------

    [Fact]
    public async Task Refresh_issues_new_tokens_and_rotates_the_stored_hash()
    {
        await SeedLoginMember();
        var (_, refreshToken) = await Login();
        var before = await Factory.QueryAsync(db => db.RefreshTokens.SingleAsync());

        await Task.Delay(1100); // the new JWT must differ from the old one (iat has 1 second resolution)
        var response = await Client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken });
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["memberId", "title", "email", "token", "refreshToken"], PropertyNames(body));
        Assert.NotEqual(refreshToken, body.GetProperty("refreshToken").GetString());

        var after = await Factory.QueryAsync(db => db.RefreshTokens.SingleAsync());
        Assert.Equal(before.Id, after.Id);
        Assert.NotEqual(before.Token, after.Token);
        Assert.True(PasswordHasher.Verify(body.GetProperty("refreshToken").GetString()!, after.Token));
    }

    [Fact]
    public async Task Refresh_with_a_missing_or_invalid_token_is_401()
    {
        var missing = await Client.PostAsJsonAsync("/api/auth/refresh-token", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Equal("jwt must be provided", (await JsonOf(missing)).GetProperty("message").GetString());

        var garbage = await Client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken = "abc" });
        Assert.Equal(HttpStatusCode.Unauthorized, garbage.StatusCode);

        var wrongKind = await Client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken = Factory.AccessTokenFor(7) });
        Assert.Equal(HttpStatusCode.Unauthorized, wrongKind.StatusCode); // an access token is not a refresh token
    }

    [Fact]
    public async Task Refresh_without_a_stored_record_is_401_invalid_refresh_token()
    {
        await SeedLoginMember();
        var refreshToken = Factory.Services.GetRequiredService<ITokenService>().SignRefreshToken(new Member { MemberId = 7, Email = Email });

        var response = await Client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Invalid refresh token", (await JsonOf(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Refresh_with_an_expired_record_deletes_it_and_is_401()
    {
        await SeedLoginMember();
        var (_, refreshToken) = await Login();
        await Factory.SeedAsync(db => db.RefreshTokens.Single().ExpiresAt = DateTime.UtcNow.AddMinutes(-1));

        var response = await Client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Refresh token has expired", (await JsonOf(response)).GetProperty("message").GetString());
        Assert.Equal(0, await Factory.QueryAsync(db => db.RefreshTokens.CountAsync()));
    }

    [Fact]
    public async Task Refresh_with_a_revoked_record_is_401()
    {
        await SeedLoginMember();
        var (_, refreshToken) = await Login();
        await Factory.SeedAsync(db => db.RefreshTokens.Single().Revoked = true);

        var response = await Client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Refresh token has been revoked", (await JsonOf(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Refresh_whose_token_does_not_match_the_stored_hash_is_401()
    {
        await SeedLoginMember();
        await Login();
        await Factory.SeedAsync(db => db.RefreshTokens.Single().Token = PasswordHasher.Hash("a completely different token"));
        var forged = Factory.Services.GetRequiredService<ITokenService>().SignRefreshToken(new Member { MemberId = 7, Email = "other@example.test", Title = "Dr" });

        var response = await Client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken = forged });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Invalid refresh token", (await JsonOf(response)).GetProperty("message").GetString());
    }
}
