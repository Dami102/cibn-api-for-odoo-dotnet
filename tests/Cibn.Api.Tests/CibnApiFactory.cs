using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cibn.Api.Data;
using Cibn.Api.Entities;
using Cibn.Api.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cibn.Api.Tests;

/// <summary>
/// Hosts the real application in-process. Databases are EF in-memory, so nothing here can reach a real system.
/// </summary>
public sealed class CibnApiFactory : WebApplicationFactory<Program>
{
    // Same secret as the Node-signed JWT vectors, so tokens made by jsonwebtoken authenticate against the real pipeline.
    public const string JwtSecret = NodeVectors.JwtSecret;
    public const string RefreshSecret = "a-different-refresh-secret-that-is-long-enough";

    public const string OdooApiKey = "cibn_live_test-key";

    private readonly string _databaseId = Guid.NewGuid().ToString("N");
    private readonly InMemoryDatabaseRoot _cibnRoot = new();
    private readonly InMemoryDatabaseRoot _journalRoot = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JWT_SECRET"] = JwtSecret,
            ["REFRESH_TOKEN_SECRET"] = RefreshSecret,
            ["ODOO_API_KEY_SHA256"] = Sha256Hex(OdooApiKey),

            // All test requests share one address, so keep the limits out of the way. RateLimitTests sets its own.
            ["RATE_LIMIT_API_KEY_PER_MIN"] = "1000000",
            ["RATE_LIMIT_IP_PER_MIN"] = "1000000",
            ["RATE_LIMIT_AUTH_PER_15_MIN"] = "1000000",
        }));

        builder.ConfigureServices(services =>
        {
            ReplaceWithInMemory<CibnDbContext>(services, $"cibn-{_databaseId}", _cibnRoot);
            ReplaceWithInMemory<JournalDbContext>(services, $"journal-{_databaseId}", _journalRoot);
        });
    }

    private static void ReplaceWithInMemory<TContext>(IServiceCollection services, string name, InMemoryDatabaseRoot root)
        where TContext : DbContext
    {
        services.RemoveAll<DbContextOptions<TContext>>();
        services.RemoveAll<TContext>();

        // EF Core 9+ keeps the provider setup of AddDbContext as a separate registration; it has to go as well.
        foreach (var descriptor in services
                     .Where(d => d.ServiceType.IsGenericType
                                 && d.ServiceType.GetGenericTypeDefinition().Name == "IDbContextOptionsConfiguration`1"
                                 && d.ServiceType.GenericTypeArguments[0] == typeof(TContext))
                     .ToList())
        {
            services.Remove(descriptor);
        }

        services.AddDbContext<TContext>(options => options.UseInMemoryDatabase(name, root));
    }

    public async Task ResetAsync()
    {
        await WithCibnAsync(async db => await db.Database.EnsureDeletedAsync());
        await WithJournalAsync(async db => await db.Database.EnsureDeletedAsync());
    }

    public async Task SeedAsync(Action<CibnDbContext> seed)
    {
        await WithCibnAsync(async db =>
        {
            seed(db);
            await db.SaveChangesAsync();
        });
    }

    public async Task SeedJournalAsync(Action<JournalDbContext> seed)
    {
        await WithJournalAsync(async db =>
        {
            seed(db);
            await db.SaveChangesAsync();
        });
    }

    public async Task<T> QueryAsync<T>(Func<CibnDbContext, Task<T>> query)
    {
        using var scope = Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<CibnDbContext>());
    }

    private async Task WithCibnAsync(Func<CibnDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<CibnDbContext>());
    }

    private async Task WithJournalAsync(Func<JournalDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<JournalDbContext>());
    }

    public static string Sha256Hex(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <summary>A valid access token for the given member id, signed with the app's real token service.</summary>
    public string AccessTokenFor(long memberId = 1, string email = "tester@example.test") =>
        Services.GetRequiredService<ITokenService>().SignAccessToken(new Member { MemberId = memberId, Email = email, Title = "Mr" });
}

/// <summary>Base class for API tests: a fresh (empty) database for every test, plus small request helpers.</summary>
public abstract class ApiTestBase(CibnApiFactory factory) : IClassFixture<CibnApiFactory>, IAsyncLifetime
{
    protected CibnApiFactory Factory { get; } = factory;

    public Task InitializeAsync() => Factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    protected HttpClient Client { get; } = factory.CreateClient();

    protected HttpClient AuthorizedClient(long memberId = 1)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"Bearer {Factory.AccessTokenFor(memberId)}");
        return client;
    }

    protected static async Task<JsonElement> JsonOf(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    protected static async Task<string> RawJson(HttpResponseMessage response) => await response.Content.ReadAsStringAsync();

    /// <summary>The records of a list response: its <c>data</c> property.</summary>
    protected static async Task<JsonElement> ListOf(HttpResponseMessage response) =>
        (await JsonOf(response)).GetProperty("data");

    /// <summary>A list response with no records on this page: 200, <c>"data": []</c>, and the given total.</summary>
    protected static async Task AssertEmptyPage(HttpResponseMessage response, int total = 0)
    {
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var body = await JsonOf(response);
        Assert.Equal(0, body.GetProperty("data").GetArrayLength());
        Assert.Equal(total, body.GetProperty("total").GetInt32());
        Assert.Equal(total.ToString(), TotalCount(response));
    }

    /// <summary>The X-Total-Count header: how many records match, across all pages.</summary>
    protected static string? TotalCount(HttpResponseMessage response) =>
        response.Headers.TryGetValues("X-Total-Count", out var values) ? values.Single() : null;

    protected static string[] PropertyNames(JsonElement element) => element.EnumerateObject().Select(p => p.Name).ToArray();
}
