using System.Net;
using System.Reflection;
using System.Security.Claims;
using Cibn.Api.Configuration;
using Cibn.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.Options;

namespace Cibn.Api.Tests;

public sealed class OdooApiKeyTests(CibnApiFactory factory) : ApiTestBase(factory), IDisposable
{
    private const string LiveKey = CibnApiFactory.OdooApiKey;
    private const string StagingKey = "cibn_staging_test-key";

    private OdooApiKeyOptions Options => Factory.Services.GetRequiredService<IOptions<OdooApiKeyOptions>>().Value;

    // The options object is shared by the tests in this class, so put the configured hash back after each one.
    public void Dispose() => Options.Sha256Hashes = CibnApiFactory.Sha256Hex(LiveKey);

    private async Task<HttpResponseMessage> Send(string? key, string path = "/api/paymentcategory", string? bearer = null, HttpMethod? method = null)
    {
        using var request = new HttpRequestMessage(method ?? HttpMethod.Get, path);
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation("X-API-Key", key);
        }

        if (bearer is not null)
        {
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {bearer}");
        }

        return await Client.SendAsync(request);
    }

    [Theory]
    [InlineData("/api/members")]
    [InlineData("/api/members/search?term=x")]
    [InlineData("/api/members/1")]
    [InlineData("/api/journals")]
    [InlineData("/api/journals/search?term=x")]
    [InlineData("/api/journals/J1")]
    [InlineData("/api/payments")]
    [InlineData("/api/payments/search?term=x")]
    [InlineData("/api/payments/T1")]
    [InlineData("/api/outstandings")]
    [InlineData("/api/outstandings/member/1")]
    [InlineData("/api/memberodooview")]
    [InlineData("/api/memberodooview/member/1")]
    [InlineData("/api/memberodooview/outstandings")]
    [InlineData("/api/paymentcategory")]
    [InlineData("/api/accountcode")]
    public async Task Every_read_endpoint_accepts_the_key_and_rejects_a_wrong_or_missing_one(string path)
    {
        // The databases are empty, so getting past authentication means 404 (or an empty list), never 401/403.
        Assert.Contains((await Send(LiveKey, path)).StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.NotFound });
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("wrong", path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(null, path)).StatusCode);
    }

    [Fact]
    public async Task Another_environments_key_the_hash_itself_and_an_empty_key_are_rejected()
    {
        var response = await Send(StagingKey);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("{\"statusCode\":401,\"message\":\"Invalid API key\"}", await RawJson(response));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(CibnApiFactory.Sha256Hex(LiveKey))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("")).StatusCode);
    }

    [Fact]
    public async Task A_wrong_key_does_not_fall_back_to_a_valid_member_token()
    {
        var token = Factory.AccessTokenFor();

        Assert.Equal(HttpStatusCode.OK, (await Send(null, bearer: token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("wrong", bearer: token)).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData(" , ,")]
    public async Task Every_key_is_rejected_when_no_valid_hash_is_configured(string configured)
    {
        Options.Sha256Hashes = configured;

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(LiveKey)).StatusCode);
    }

    [Fact]
    public async Task Both_keys_work_while_one_is_being_replaced()
    {
        Options.Sha256Hashes = $"{CibnApiFactory.Sha256Hex("old")}, {CibnApiFactory.Sha256Hex("new").ToUpperInvariant()}";

        Assert.Equal(HttpStatusCode.OK, (await Send("old")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send("new")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(LiveKey)).StatusCode);
    }

    [Theory]
    [InlineData("GET", true)]
    [InlineData("HEAD", true)]
    [InlineData("POST", false)]
    [InlineData("PUT", false)]
    [InlineData("PATCH", false)]
    [InlineData("DELETE", false)]
    public async Task The_policy_limits_the_key_to_reading_but_not_member_tokens(string method, bool allowed)
    {
        var authorization = Factory.Services.GetRequiredService<IAuthorizationService>();
        var http = new DefaultHttpContext();
        http.Request.Method = method;

        var odoo = new ClaimsPrincipal(new ClaimsIdentity([], ReadAccess.ApiKeyScheme));
        var member = new ClaimsPrincipal(new ClaimsIdentity([], "AuthenticationTypes.Federation"));

        Assert.Equal(allowed, (await authorization.AuthorizeAsync(odoo, http, ReadAccess.Policy)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(member, http, ReadAccess.Policy)).Succeeded);
    }

    [Fact]
    public void Only_get_endpoints_use_the_read_policy()
    {
        var writes = typeof(Program).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttributes<HttpMethodAttribute>().Any(a => a.HttpMethods.Any(m => m is not ("GET" or "HEAD"))))
            .Where(method => method.GetCustomAttributes<AuthorizeAttribute>()
                .Concat(method.DeclaringType!.GetCustomAttributes<AuthorizeAttribute>())
                .Any(a => a.Policy == ReadAccess.Policy));

        Assert.Empty(writes);
    }

    [Fact]
    public async Task Swagger_offers_the_key_on_read_endpoints_only()
    {
        var doc = await JsonOf(await Client.GetAsync("/api-docs/v1/swagger.json"));

        var scheme = doc.GetProperty("components").GetProperty("securitySchemes").GetProperty("apiKeyAuth");
        Assert.Equal("apiKey", scheme.GetProperty("type").GetString());
        Assert.Equal("header", scheme.GetProperty("in").GetString());
        Assert.Equal("X-API-Key", scheme.GetProperty("name").GetString());

        var paths = doc.GetProperty("paths");
        var security = paths.GetProperty("/api/journals").GetProperty("get").GetProperty("security");
        Assert.Equal(["bearerAuth", "apiKeyAuth"], security.EnumerateArray().SelectMany(PropertyNames));
        Assert.False(paths.GetProperty("/api/auth/login").GetProperty("post").TryGetProperty("security", out _));
    }
}
