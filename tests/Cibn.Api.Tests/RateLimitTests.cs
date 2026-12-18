using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Cibn.Api.Tests;

public sealed class RateLimitTests(CibnApiFactory factory) : IClassFixture<CibnApiFactory>
{
    private const string TooMany = "{\"statusCode\":429,\"message\":\"Too many requests, try again later\"}";

    /// <summary>A fresh app with its own limits, so each test starts with empty counters.</summary>
    private HttpClient ClientWithLimits(int key, int ip, int auth) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RATE_LIMIT_API_KEY_PER_MIN"] = key.ToString(),
                    ["RATE_LIMIT_IP_PER_MIN"] = ip.ToString(),
                    ["RATE_LIMIT_AUTH_PER_15_MIN"] = auth.ToString(),
                })))
            .CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<HttpResponseMessage> Get(HttpClient client, string path, string? apiKey = null, string? forwardedFor = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (apiKey is not null)
        {
            request.Headers.TryAddWithoutValidation("X-API-Key", apiKey);
        }

        if (forwardedFor is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        }

        return await client.SendAsync(request);
    }

    private static async Task<List<HttpStatusCode>> Statuses(int times, Func<Task<HttpResponseMessage>> send)
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < times; i++)
        {
            statuses.Add((await send()).StatusCode);
        }

        return statuses;
    }

    [Fact]
    public async Task A_valid_api_key_has_its_own_limit_then_gets_429_with_retry_after()
    {
        var client = ClientWithLimits(key: 3, ip: 1, auth: 1);

        var allowed = await Statuses(3, () => Get(client, "/api/paymentcategory", CibnApiFactory.OdooApiKey));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK], allowed);

        var blocked = await Get(client, "/api/paymentcategory", CibnApiFactory.OdooApiKey);
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal(TooMany, await blocked.Content.ReadAsStringAsync());
        Assert.True(blocked.Headers.TryGetValues("Retry-After", out var retryAfter));
        Assert.InRange(int.Parse(retryAfter.Single()), 1, 60);
    }

    [Fact]
    public async Task Invalid_keys_count_against_the_ip_limit()
    {
        var client = ClientWithLimits(key: 100, ip: 2, auth: 100);

        // A new made-up key each time must not buy a new allowance.
        var statuses = await Statuses(3, () => Get(client, "/api/members", $"made-up-{Guid.NewGuid()}"));

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests], statuses);
    }

    [Fact]
    public async Task The_api_key_allowance_is_apart_from_the_ip_allowance()
    {
        var client = ClientWithLimits(key: 100, ip: 2, auth: 100);

        await Statuses(2, () => Get(client, "/api/members"));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Get(client, "/api/members")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Get(client, "/api/members", CibnApiFactory.OdooApiKey)).StatusCode);
    }

    [Fact]
    public async Task Login_attempts_are_limited_per_ip()
    {
        var client = ClientWithLimits(key: 100, ip: 100, auth: 2);

        var statuses = await Statuses(3, () =>
            client.PostAsJsonAsync("/api/auth/login", new { email = "a@b.c", password = "wrong" }));

        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, statuses.Take(2));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[2]);
    }

    [Fact]
    public async Task Each_forwarded_client_ip_is_counted_separately()
    {
        var client = ClientWithLimits(key: 100, ip: 1, auth: 100);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(client, "/api/members", forwardedFor: "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Get(client, "/api/members", forwardedFor: "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(client, "/api/members", forwardedFor: "203.0.113.2")).StatusCode);
    }

    [Fact]
    public async Task The_api_docs_are_not_limited()
    {
        var client = ClientWithLimits(key: 1, ip: 1, auth: 1);

        var statuses = await Statuses(3, () => Get(client, "/api-docs/v1/swagger.json"));

        Assert.All(statuses, status => Assert.Equal(HttpStatusCode.OK, status));
    }
}
