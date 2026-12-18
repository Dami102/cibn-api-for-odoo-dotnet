using Cibn.Api.Services;
using System.Net;
using System.Text.Json;
using Cibn.Api.Entities;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cibn.Api.Tests;

public sealed class InfrastructureApiTests(CibnApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Cors_preflight_allows_any_origin_and_the_headers_the_original_listed()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/members");
        request.Headers.Add("Origin", "https://odoo.example.test");
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        var response = await Client.SendAsync(request);

        Assert.True(response.IsSuccessStatusCode, $"preflight returned {(int)response.StatusCode}");
        Assert.Equal("*", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        var allowedHeaders = string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")).ToLowerInvariant();
        foreach (var header in new[] { "authorization", "content-type" })
        {
            Assert.Contains(header, allowedHeaders);
        }
    }

    [Fact]
    public async Task Cors_headers_are_present_on_error_responses_too()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/members");
        request.Headers.Add("Origin", "https://odoo.example.test");

        var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("*", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task Swagger_ui_is_served_at_api_docs()
    {
        var response = await Client.GetAsync("/api-docs/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("swagger", (await response.Content.ReadAsStringAsync()).ToLowerInvariant());
    }

    [Fact]
    public async Task Swagger_document_describes_the_whole_api()
    {
        var response = await Client.GetAsync("/api-docs/v1/swagger.json");
        var doc = await JsonOf(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("CIBN API Documentation For Member, Journal and Payment Management", doc.GetProperty("info").GetProperty("title").GetString());
        Assert.Equal("1.0.0", doc.GetProperty("info").GetProperty("version").GetString());
        Assert.Equal("ISC", doc.GetProperty("info").GetProperty("license").GetProperty("name").GetString());

        var scheme = doc.GetProperty("components").GetProperty("securitySchemes").GetProperty("bearerAuth");
        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        Assert.Equal("JWT", scheme.GetProperty("bearerFormat").GetString());
        Assert.True(doc.GetProperty("security").GetArrayLength() > 0); // declared globally, like the original

        var operations = doc.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(op => $"{op.Name.ToUpperInvariant()} {path.Name}"))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string[] expected =
        [
            "POST /api/auth/login", "POST /api/auth/register", "POST /api/auth/refresh-token",
            "GET /api/members", "GET /api/members/search", "GET /api/members/{id}",
            "GET /api/journals", "GET /api/journals/search", "GET /api/journals/{seqno}",
            "GET /api/payments", "GET /api/payments/search", "GET /api/payments/{transactionId}",
            "GET /api/outstandings", "GET /api/outstandings/member/{memberId}",
            "GET /api/memberodooview", "GET /api/memberodooview/member/{memberId}", "GET /api/memberodooview/outstandings",
            "GET /api/paymentcategory", "GET /api/accountcode",
        ];
        Assert.Empty(expected.Except(operations));
        Assert.Equal(expected.Length, operations.Count); // and nothing extra is exposed
    }

    [Fact]
    public async Task Swagger_shows_the_parameter_descriptions_written_in_the_xml_comments()
    {
        var doc = await JsonOf(await Client.GetAsync("/api-docs/v1/swagger.json"));

        var parameters = doc.GetProperty("paths").GetProperty("/api/payments").GetProperty("get").GetProperty("parameters");
        var memberNo = parameters.EnumerateArray().Single(p => p.GetProperty("name").GetString() == "memberNo");

        Assert.Equal("Filter by member number", memberNo.GetProperty("description").GetString());
        Assert.Equal("query", memberNo.GetProperty("in").GetString());
    }

    [Fact]
    public async Task Unknown_routes_are_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("/api/nothing-here")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Unexpected_failures_are_a_json_500_with_the_message_and_never_a_stack_trace()
    {
        // Swap in a service that fails the way a broken dependency would.
        using var failing = Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<ICibnPaymentCategoryService>();
            services.AddScoped<ICibnPaymentCategoryService, FailingPaymentCategoryService>();
        }));
        var client = failing.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"Bearer {Factory.AccessTokenFor()}");

        var response = await client.GetAsync("/api/paymentcategory");
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(["statusCode", "message"], PropertyNames(body));
        Assert.Equal(500, body.GetProperty("statusCode").GetInt32());
        Assert.DoesNotContain(" at ", body.GetProperty("message").GetString());
    }

    private sealed class FailingPaymentCategoryService : ICibnPaymentCategoryService
    {
        public Task<Paged<PaymentCategory>> GetAllAsync(int? page, int? limit, SortOrder sort = SortOrder.Desc, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Something went wrong");
    }
}
