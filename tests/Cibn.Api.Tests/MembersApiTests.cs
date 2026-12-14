using System.Net;
using Cibn.Api.Entities;

namespace Cibn.Api.Tests;

public sealed class MembersApiTests(CibnApiFactory factory) : ApiTestBase(factory)
{
    private Task SeedThreeMembers() => Factory.SeedAsync(db => db.Members.AddRange(
        new Member
        {
            MemberId = 1, Title = "Mrs", Surname = "Lasisi", FirstName = "Ibrahim", OtherName = null,
            Email = "ibrahim@example.test", Mobile = "08198537435", Category = "F", Status = "A",
            Password = "hash-never-returned", CibnBranch = "Lagos", Zone = "Z1", Country = "NG",
            Dob = new DateTime(1980, 2, 3, 4, 5, 6, DateTimeKind.Utc), OfficeEmail = "ibrahim@work.test", Nin = "123",
            McibYear = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        },
        new Member
        {
            MemberId = 2, Surname = "Doe", FirstName = "John", OtherName = "K.",
            Email = "john@example.test", Mobile = "07000000001", Category = "A", Password = "x",
        },
        new Member
        {
            MemberId = 3, Surname = "Okafor", FirstName = "Ngozi",
            Email = "ngozi@example.test", Mobile = "07000000002", Category = "F", Password = "x",
        }));

    // ---- authentication (auth.middleware.ts) ----------------------------------------------------------------------

    [Fact]
    public async Task Requests_without_a_token_get_401_in_the_standard_error_shape()
    {
        var response = await Client.GetAsync("/api/members");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("{\"statusCode\":401,\"message\":\"Unauthorised User\"}", await RawJson(response));
        Assert.Equal("application/json; charset=utf-8", response.Content.Headers.ContentType?.ToString());
    }

    [Fact]
    public async Task A_token_signed_by_the_node_api_is_accepted()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/members");
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {NodeVectors.JwtValid}");

        var response = await Client.SendAsync(request);

        // Authenticated; the only reason for 404 is that the database is empty.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("expired", "jwt expired")]
    [InlineData("tampered", "invalid signature")]
    [InlineData("garbage", "jwt malformed")]
    public async Task Bad_tokens_get_401_with_a_reason(string kind, string message)
    {
        var token = kind switch
        {
            "expired" => NodeVectors.JwtExpired,
            "tampered" => NodeVectors.JwtTampered,
            _ => "abc",
        };
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/members");
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

        var response = await Client.SendAsync(request);
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(401, body.GetProperty("statusCode").GetInt32());
        Assert.Equal(message, body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task The_scheme_name_is_ignored_and_the_second_word_is_the_token()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/members");
        request.Headers.TryAddWithoutValidation("Authorization", $"Whatever {NodeVectors.JwtValid}");

        Assert.Equal(HttpStatusCode.NotFound, (await Client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task A_refresh_token_cannot_be_used_as_an_access_token()
    {
        var refreshToken = Factory.Services.GetRequiredService<Cibn.Api.Security.ITokenService>()
            .SignRefreshToken(new Member { MemberId = 1, Email = "a@b.c" });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/members");
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {refreshToken}");

        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.SendAsync(request)).StatusCode);
    }

    // ---- GET /api/members ----------------------------------------------------------------------------------------

    [Fact]
    public async Task Empty_result_is_404_with_no_details_property()
    {
        var response = await AuthorizedClient().GetAsync("/api/members");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("{\"statusCode\":404,\"message\":\"No members found\"}", await RawJson(response));
    }

    [Fact]
    public async Task Lists_members_in_the_documented_shape_and_never_leaks_the_password()
    {
        await SeedThreeMembers();

        var response = await AuthorizedClient().GetAsync("/api/members");
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, body.GetArrayLength());
        Assert.DoesNotContain("hash-never-returned", await RawJson(response));

        var first = body[0];
        string[] listFields =
        [
            "memberId", "title", "email", "category", "status", "paymentStatus", "bankName", "country", "gender",
            "address", "stateId", "presentPosition", "officePhone", "telephone", "institutionStatus", "dob",
            "fullName", "phoneNumber", "branch", "zone",
        ];
        Assert.Equal(listFields.Order(), PropertyNames(first).Order()); // exactly these fields (key order is irrelevant)
        Assert.Equal(1, first.GetProperty("memberId").GetInt64());
        Assert.Equal("Lasisi Ibrahim", first.GetProperty("fullName").GetString()); // no literal "null" for the missing other name
        Assert.Equal("08198537435", first.GetProperty("phoneNumber").GetString());
        Assert.Equal("Lagos", first.GetProperty("branch").GetString());
        Assert.Equal("1980-02-03T04:05:06.000Z", first.GetProperty("dob").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, first.GetProperty("bankName").ValueKind);
        Assert.Equal("Doe John K.", body[1].GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task Filters_by_category_and_pages()
    {
        await SeedThreeMembers();
        var client = AuthorizedClient();

        var founders = await JsonOf(await client.GetAsync("/api/members?category=F"));
        Assert.Equal(new long[] { 1L, 3L }, founders.EnumerateArray().Select(m => m.GetProperty("memberId").GetInt64()));

        var secondPage = await JsonOf(await client.GetAsync("/api/members?limit=1&page=2"));
        Assert.Equal(new long[] { 2L }, secondPage.EnumerateArray().Select(m => m.GetProperty("memberId").GetInt64()));

        var beyond = await client.GetAsync("/api/members?limit=1&page=9");
        Assert.Equal(HttpStatusCode.NotFound, beyond.StatusCode);
    }

    [Fact]
    public async Task Garbage_or_non_positive_paging_falls_back_to_page_1_of_10()
    {
        await SeedThreeMembers();

        var response = await JsonOf(await AuthorizedClient().GetAsync("/api/members?page=abc&limit=0"));

        Assert.Equal(3, response.GetArrayLength());
    }

    [Fact]
    public async Task Status_state_branch_and_search_term_are_accepted_but_do_not_narrow_the_list()
    {
        // Same as the original implementation: only `category` filters this listing.
        await SeedThreeMembers();

        var response = await JsonOf(await AuthorizedClient().GetAsync("/api/members?status=Z&state=Z&branch=Z&searchTerm=Z"));

        Assert.Equal(3, response.GetArrayLength());
    }

    // ---- GET /api/members/{id} -----------------------------------------------------------------------------------

    [Fact]
    public async Task Returns_one_member_with_the_detailed_fields()
    {
        await SeedThreeMembers();

        var response = await AuthorizedClient().GetAsync("/api/members/1");
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, body.GetProperty("memberId").GetInt64());
        Assert.Equal("ibrahim@work.test", body.GetProperty("officeEmail").GetString());
        Assert.Equal("123", body.GetProperty("nin").GetString());
        Assert.Equal("2001-01-01T00:00:00.000Z", body.GetProperty("mcibYear").GetString());
        string[] detailFields =
        [
            "memberId", "title", "email", "category", "status", "paymentStatus", "bankName", "country", "gender",
            "address", "stateId", "presentPosition", "officePhone", "telephone", "institutionStatus", "dob",
            "fullName", "phoneNumber", "branch", "zone",
            "officeEmail", "nin", "examStage", "regDate", "department", "mcibYear", "fcibYear", "hcibYear",
        ];
        Assert.Equal(detailFields.Order(), PropertyNames(body).Order());
    }

    [Fact]
    public async Task Unknown_member_is_404_member_not_found()
    {
        var response = await AuthorizedClient().GetAsync("/api/members/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("{\"statusCode\":404,\"message\":\"Member not found\"}", await RawJson(response));
    }

    [Fact]
    public async Task A_non_numeric_id_is_a_clean_400_rather_than_a_server_error()
    {
        var response = await AuthorizedClient().GetAsync("/api/members/abc");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(400, (await JsonOf(response)).GetProperty("statusCode").GetInt32());
    }

    // ---- GET /api/members/search ---------------------------------------------------------------------------------

    [Theory]
    [InlineData("Lasisi", new long[] { 1 })]          // surname
    [InlineData("ngozi@", new long[] { 3 })]          // email
    [InlineData("0700000000", new long[] { 2, 3 })]   // mobile prefix
    [InlineData("K.", new long[] { 2 })]              // other name
    [InlineData("ibra", new long[] { 1 })]            // first name, any position
    public async Task Search_matches_email_names_and_mobile_anywhere_in_the_value(string term, long[] expectedIds)
    {
        await SeedThreeMembers();

        var body = await JsonOf(await AuthorizedClient().GetAsync($"/api/members/search?term={Uri.EscapeDataString(term)}"));

        Assert.Equal(expectedIds, body.EnumerateArray().Select(m => m.GetProperty("memberId").GetInt64()));
    }

    [Fact]
    public async Task Search_with_no_match_or_no_term_is_404()
    {
        await SeedThreeMembers();
        var client = AuthorizedClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/members/search?term=NonExistentTerm")).StatusCode);

        var missing = await client.GetAsync("/api/members/search");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("{\"statusCode\":404,\"message\":\"No members found\"}", await RawJson(missing));
    }

    [Fact]
    public async Task Search_route_is_not_swallowed_by_the_id_route()
    {
        await SeedThreeMembers();

        var response = await AuthorizedClient().GetAsync("/api/members/search?term=Doe");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Trailing_slashes_and_route_casing_do_not_matter_like_in_express()
    {
        await SeedThreeMembers();
        var client = AuthorizedClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/members/")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/API/Members")).StatusCode);
    }
}
