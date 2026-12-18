using System.Net;
using System.Text.Json;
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

        // Authenticated; the database is empty, so the list is empty.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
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

        Assert.Equal(HttpStatusCode.OK, (await Client.SendAsync(request)).StatusCode);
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
    public async Task Empty_result_is_200_with_an_empty_array_and_a_zero_total()
    {
        var response = await AuthorizedClient().GetAsync("/api/members");
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["data", "total", "page", "limit", "totalPages"], PropertyNames(body));
        Assert.Equal(0, body.GetProperty("data").GetArrayLength());
        Assert.Equal(0, body.GetProperty("total").GetInt32());
        Assert.Equal(1, body.GetProperty("page").GetInt32());
        Assert.Equal(10, body.GetProperty("limit").GetInt32());
        Assert.Equal(0, body.GetProperty("totalPages").GetInt32());
        Assert.Equal("0", TotalCount(response));
    }

    [Fact]
    public async Task Lists_members_in_the_documented_shape_and_never_leaks_the_password()
    {
        await SeedThreeMembers();

        var response = await AuthorizedClient().GetAsync("/api/members?sort=asc");
        var body = await ListOf(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, body.GetArrayLength());
        Assert.Equal("3", TotalCount(response));
        Assert.DoesNotContain("hash-never-returned", await RawJson(response));

        var first = body[0];
        string[] listFields =
        [
            "memberId", "Memberid", "title", "email", "category", "status", "paymentStatus", "bankName", "country",
            "gender", "address", "state", "stateId", "presentPosition", "officePhone", "telephone",
            "institutionStatus", "dob", "fullName", "phoneNumber", "branch", "zone",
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

        var founders = await ListOf(await client.GetAsync("/api/members?category=F"));
        Assert.Equal(new long[] { 3L, 1L }, founders.EnumerateArray().Select(m => m.GetProperty("memberId").GetInt64()));

        var secondPage = await ListOf(await client.GetAsync("/api/members?limit=1&page=2"));
        Assert.Equal(new long[] { 2L }, secondPage.EnumerateArray().Select(m => m.GetProperty("memberId").GetInt64()));

        var beyond = await client.GetAsync("/api/members?limit=1&page=9");
        await AssertEmptyPage(beyond, total: 3); // still the number of members, not of this page
    }

    [Fact]
    public async Task Members_come_back_in_member_id_order_whatever_order_they_were_added()
    {
        await Factory.SeedAsync(db => db.Members.AddRange(
            new Member { MemberId = 9, Email = "9@x.test", Password = "x" },
            new Member { MemberId = 2, Email = "2@x.test", Password = "x" },
            new Member { MemberId = 5, Email = "5@x.test", Password = "x" }));
        var client = AuthorizedClient();

        long[] Ids(JsonElement list) => list.EnumerateArray().Select(m => m.GetProperty("memberId").GetInt64()).ToArray();

        // Newest (highest ID) first unless sort=asc.
        Assert.Equal(new long[] { 9, 5, 2 }, Ids(await ListOf(await client.GetAsync("/api/members"))));
        Assert.Equal(new long[] { 9, 5, 2 }, Ids(await ListOf(await client.GetAsync("/api/members?sort=DESC"))));
        Assert.Equal(new long[] { 2, 5, 9 }, Ids(await ListOf(await client.GetAsync("/api/members?sort=asc"))));
        Assert.Equal(new long[] { 2, 5, 9 }, Ids(await ListOf(await client.GetAsync("/api/members/search?term=x.test&sort=asc"))));
    }

    [Theory]
    [InlineData("/api/members?sort=sideways")]
    [InlineData("/api/members/search?term=x&sort=up")]
    public async Task An_unknown_sort_is_a_400(string path)
    {
        var response = await AuthorizedClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("{\"statusCode\":400,\"message\":\"sort must be asc or desc\"}", await RawJson(response));
    }

    [Fact]
    public async Task The_response_reports_the_page_details()
    {
        await Factory.SeedAsync(db => db.Members.AddRange(Enumerable.Range(1, 25)
            .Select(id => new Member { MemberId = id, Email = $"{id}@x.test", Password = "x" })));

        var body = await JsonOf(await AuthorizedClient().GetAsync("/api/members?page=3&limit=10"));

        Assert.Equal(5, body.GetProperty("data").GetArrayLength());
        Assert.Equal(25, body.GetProperty("total").GetInt32());
        Assert.Equal(3, body.GetProperty("page").GetInt32());
        Assert.Equal(10, body.GetProperty("limit").GetInt32());
        Assert.Equal(3, body.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task A_limit_above_the_maximum_is_capped_at_500()
    {
        await Factory.SeedAsync(db => db.Members.AddRange(Enumerable.Range(1, 520)
            .Select(id => new Member { MemberId = id, Email = $"{id}@x.test", Password = "x" })));

        var response = await AuthorizedClient().GetAsync("/api/members?limit=100000");

        var body = await JsonOf(response);
        Assert.Equal(500, body.GetProperty("data").GetArrayLength());
        Assert.Equal(500, body.GetProperty("limit").GetInt32());
        Assert.Equal("520", TotalCount(response));
    }

    [Fact]
    public async Task Garbage_or_non_positive_paging_falls_back_to_page_1_of_10()
    {
        await SeedThreeMembers();

        var response = await JsonOf(await AuthorizedClient().GetAsync("/api/members?page=abc&limit=0"));

        Assert.Equal(3, response.GetProperty("data").GetArrayLength());
        Assert.Equal(1, response.GetProperty("page").GetInt32());
        Assert.Equal(10, response.GetProperty("limit").GetInt32());
    }

    [Fact]
    public async Task Status_state_and_branch_narrow_the_list_but_search_term_does_not()
    {
        await Factory.SeedAsync(db => db.Members.AddRange(
            new Member { MemberId = 1, Email = "1@x.test", Password = "x", Status = "A", StateId = "LAG", CibnBranch = "Ikeja" },
            new Member { MemberId = 2, Email = "2@x.test", Password = "x", Status = "N", StateId = "LAG", CibnBranch = "Ikeja" },
            new Member { MemberId = 3, Email = "3@x.test", Password = "x", Status = "A", StateId = "ABU", CibnBranch = "Ikeja" },
            new Member { MemberId = 4, Email = "4@x.test", Password = "x", Status = "A", StateId = "LAG", CibnBranch = "Abuja" }));
        var client = AuthorizedClient();

        long[] Ids(JsonElement list) => list.EnumerateArray().Select(m => m.GetProperty("memberId").GetInt64()).ToArray();

        Assert.Equal(new long[] { 4, 3, 1 }, Ids(await ListOf(await client.GetAsync("/api/members?status=A"))));
        Assert.Equal(new long[] { 4, 2, 1 }, Ids(await ListOf(await client.GetAsync("/api/members?state=LAG"))));
        Assert.Equal(new long[] { 3, 2, 1 }, Ids(await ListOf(await client.GetAsync("/api/members?branch=Ikeja"))));
        Assert.Equal(new long[] { 1 }, Ids(await ListOf(await client.GetAsync("/api/members?status=A&state=LAG&branch=Ikeja"))));
        Assert.Equal(4, (await ListOf(await client.GetAsync("/api/members?searchTerm=Z"))).GetArrayLength());
    }

    // ---- state and member ID fields --------------------------------------------------------------------------------

    private Task SeedMemberWithStateName() => Factory.SeedAsync(db =>
    {
        db.Members.Add(new Member { MemberId = 7, Email = "7@x.test", Password = "x", StateId = "LAG" });
        db.Members.Add(new Member { MemberId = 8, Email = "8@x.test", Password = "x", StateId = "XYZ" });
        db.MembersOdooView.Add(new MembersOdooView { MemberId = 7, State = "Lagos" });
    });

    [Fact]
    public async Task The_list_carries_both_id_spellings_and_both_the_state_code_and_the_state_name()
    {
        await SeedMemberWithStateName();

        var body = await ListOf(await AuthorizedClient().GetAsync("/api/members?sort=asc"));

        var lagos = body[0];
        Assert.Equal(7, lagos.GetProperty("memberId").GetInt64());
        Assert.Equal(7, lagos.GetProperty("Memberid").GetInt64());
        Assert.Equal("LAG", lagos.GetProperty("stateId").GetString());
        Assert.Equal("Lagos", lagos.GetProperty("state").GetString());

        // The view has no row for member 8, so there is no name to give.
        Assert.Equal("XYZ", body[1].GetProperty("stateId").GetString());
        Assert.Equal(JsonValueKind.Null, body[1].GetProperty("state").ValueKind);
    }

    [Fact]
    public async Task One_member_and_a_search_carry_the_same_fields()
    {
        await SeedMemberWithStateName();
        var client = AuthorizedClient();

        var one = await JsonOf(await client.GetAsync("/api/members/7"));
        var search = (await ListOf(await client.GetAsync("/api/members/search?term=7@x"))).EnumerateArray().Single();

        foreach (var member in new[] { one, search })
        {
            Assert.Equal(7, member.GetProperty("Memberid").GetInt64());
            Assert.Equal("LAG", member.GetProperty("stateId").GetString());
            Assert.Equal("Lagos", member.GetProperty("state").GetString());
        }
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
            "memberId", "Memberid", "title", "email", "category", "status", "paymentStatus", "bankName", "country",
            "gender", "address", "state", "stateId", "presentPosition", "officePhone", "telephone",
            "institutionStatus", "dob", "fullName", "phoneNumber", "branch", "zone",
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
    [InlineData("0700000000", new long[] { 3, 2 })]   // mobile prefix, highest member ID first
    [InlineData("K.", new long[] { 2 })]              // other name
    [InlineData("ibra", new long[] { 1 })]            // first name, any position
    public async Task Search_matches_email_names_and_mobile_anywhere_in_the_value(string term, long[] expectedIds)
    {
        await SeedThreeMembers();

        var body = await ListOf(await AuthorizedClient().GetAsync($"/api/members/search?term={Uri.EscapeDataString(term)}"));

        Assert.Equal(expectedIds, body.EnumerateArray().Select(m => m.GetProperty("memberId").GetInt64()));
    }

    [Fact]
    public async Task Search_with_no_match_is_an_empty_array_and_with_no_term_is_a_400()
    {
        await SeedThreeMembers();
        var client = AuthorizedClient();

        await AssertEmptyPage(await client.GetAsync("/api/members/search?term=NonExistentTerm"));

        var missing = await client.GetAsync("/api/members/search");
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal("{\"statusCode\":400,\"message\":\"term is required\"}", await RawJson(missing));
    }

    [Fact]
    public async Task Search_is_limited_even_when_the_request_gives_no_limit()
    {
        await Factory.SeedAsync(db => db.Members.AddRange(Enumerable.Range(1, 130)
            .Select(id => new Member { MemberId = id, Surname = "Common", Email = $"{id}@x.test", Password = "x" })));
        var client = AuthorizedClient();

        var byDefault = await client.GetAsync("/api/members/search?term=Common");
        Assert.Equal(100, (await ListOf(byDefault)).GetArrayLength());
        Assert.Equal("130", TotalCount(byDefault));

        // Highest member ID first: page 1 is 130..31, page 2 is 30..1.
        var secondPage = await ListOf(await client.GetAsync("/api/members/search?term=Common&page=2"));
        Assert.Equal(30, secondPage.GetArrayLength());
        Assert.Equal(30, secondPage[0].GetProperty("memberId").GetInt64());

        Assert.Equal(5, (await ListOf(await client.GetAsync("/api/members/search?term=Common&limit=5"))).GetArrayLength());
        Assert.Equal(130, (await ListOf(await client.GetAsync("/api/members/search?term=Common&limit=100000"))).GetArrayLength());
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
