using System.Net;
using System.Text.Json;
using Cibn.Api.Entities;

namespace Cibn.Api.Tests;

public sealed class PaymentsApiTests(CibnApiFactory factory) : ApiTestBase(factory)
{
    private static PaymentDetail Payment(
        int id, string transactionId, string memberNo, decimal amount, DateTime paid, string option = "BANK",
        string? paystack = null, string paymentId = "P1", string year = "2024") => new()
    {
        Id = id, TransactionId = transactionId, MemberNo = memberNo, Amount = amount, DatePaid = paid,
        PaymentOption = option, PayStackRef = paystack, PaymentId = paymentId, CYear = year,
    };

    private static DateTime Utc(int y, int m, int d, int h = 0, int min = 0) => new(y, m, d, h, min, 0, DateTimeKind.Utc);

    private Task Seed() => Factory.SeedAsync(db => db.PaymentDetails.AddRange(
        Payment(1, "T1", "M001", 50000.00m, Utc(2024, 1, 15, 10, 30), "BANK", "PS1"),
        Payment(2, "T2", "M002", 1234.50m, Utc(2024, 2, 10), "CARD", "PS2", "P2", "2023"),
        Payment(3, "T3", "M001", 10m, Utc(2024, 3, 5), "BANK")));

    private static string[] Transactions(JsonElement list) =>
        list.EnumerateArray().Select(p => p.GetProperty("transactionId").GetString()!).ToArray();

    [Fact]
    public async Task Requires_a_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/payments/search?term=x")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/payments/T1")).StatusCode);
    }

    [Fact]
    public async Task Lists_newest_first_in_the_documented_shape()
    {
        await Seed();

        var response = await AuthorizedClient().GetAsync("/api/payments");
        var raw = await RawJson(response);
        var body = JsonDocument.Parse(raw).RootElement.GetProperty("data");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["T3", "T2", "T1"], Transactions(body));
        Assert.Equal(
            new[] { "id", "memberNo", "paymentId", "amount", "cYear", "paymentOption", "datePaid", "transactionId", "payStackRef" }.Order(),
            PropertyNames(body[2]).Order());
        Assert.Contains("\"amount\":50000,", raw); // plain numbers, like the JS number it used to be
        Assert.Contains("\"amount\":1234.5,", raw);
        Assert.Equal("2024-01-15T10:30:00.000Z", body[2].GetProperty("datePaid").GetString());
        Assert.Equal(JsonValueKind.Null, body[0].GetProperty("payStackRef").ValueKind);
    }

    [Fact]
    public async Task Filters_combine_with_and()
    {
        await Seed();
        var client = AuthorizedClient();

        Assert.Equal(["T3", "T1"], Transactions(await ListOf(await client.GetAsync("/api/payments?memberNo=M001"))));
        Assert.Equal(["T2"], Transactions(await ListOf(await client.GetAsync("/api/payments?paymentOption=CARD"))));
        Assert.Equal(["T2"], Transactions(await ListOf(await client.GetAsync("/api/payments?cYear=2023"))));
        Assert.Equal(["T2"], Transactions(await ListOf(await client.GetAsync("/api/payments?paymentId=P2"))));
        Assert.Equal(["T1"], Transactions(await ListOf(await client.GetAsync("/api/payments?payStackRef=PS1"))));
        Assert.Equal(["T1"], Transactions(await ListOf(await client.GetAsync("/api/payments?memberNo=M001&paymentOption=BANK&cYear=2024&transactionId=T1"))));

        await AssertEmptyPage(await client.GetAsync("/api/payments?memberNo=M002&paymentOption=BANK"));
    }

    [Fact]
    public async Task Date_range_is_inclusive_at_both_ends_and_dates_without_a_time_mean_utc_midnight()
    {
        await Seed();
        var client = AuthorizedClient();

        // T2 was paid exactly at 2024-02-10T00:00:00Z = the end of the range; T1 on the 15th at 10:30 is inside.
        var range = await ListOf(await client.GetAsync("/api/payments?startDate=2024-01-15&endDate=2024-02-10"));
        Assert.Equal(["T2", "T1"], Transactions(range));

        var exactBounds = await ListOf(await client.GetAsync("/api/payments?startDate=2024-02-10T00:00:00Z&endDate=2024-02-10T00:00:00Z"));
        Assert.Equal(["T2"], Transactions(exactBounds));

        // Without an end date, "now" is used.
        var openEnded = await ListOf(await client.GetAsync("/api/payments?startDate=2024-02-01"));
        Assert.Equal(["T3", "T2"], Transactions(openEnded));

        // An end date on its own is ignored (no start => no date filter).
        var endOnly = await ListOf(await client.GetAsync("/api/payments?endDate=2020-01-01"));
        Assert.Equal(3, endOnly.GetArrayLength());
    }

    [Fact]
    public async Task An_unparseable_date_is_a_400()
    {
        var response = await AuthorizedClient().GetAsync("/api/payments?startDate=yesterday-ish");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("startDate", (await JsonOf(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Pages_the_results()
    {
        await Seed();
        var client = AuthorizedClient();

        var first = await client.GetAsync("/api/payments?limit=2");
        Assert.Equal(["T3", "T2"], Transactions(await ListOf(first)));
        Assert.Equal("3", TotalCount(first)); // all matching payments, not just this page
        Assert.Equal(["T1"], Transactions(await ListOf(await client.GetAsync("/api/payments?limit=2&page=2"))));
    }

    [Fact]
    public async Task Payments_that_share_a_date_keep_a_stable_order_across_pages()
    {
        // The staging data has many payments on 2024-12-31; ties are broken by id (in the same direction as the date)
        // so paging never repeats or skips.
        await Factory.SeedAsync(db => db.PaymentDetails.AddRange(
            Enumerable.Range(1, 6).Select(id => Payment(id, $"T{id}", "M", 1m, Utc(2024, 12, 31)))));
        var client = AuthorizedClient();

        async Task<List<string>> AllPages(string sort)
        {
            var seen = new List<string>();
            foreach (var page in new[] { 1, 2, 3 })
            {
                seen.AddRange(Transactions(await ListOf(await client.GetAsync($"/api/payments?limit=2&page={page}{sort}"))));
            }

            return seen;
        }

        Assert.Equal(["T6", "T5", "T4", "T3", "T2", "T1"], await AllPages(""));
        Assert.Equal(["T1", "T2", "T3", "T4", "T5", "T6"], await AllPages("&sort=asc"));
    }

    [Fact]
    public async Task Sort_asc_lists_oldest_first()
    {
        await Seed();
        var client = AuthorizedClient();

        Assert.Equal(["T1", "T2", "T3"], Transactions(await ListOf(await client.GetAsync("/api/payments?sort=asc"))));
        Assert.Equal(["T1", "T3"], Transactions(await ListOf(await client.GetAsync("/api/payments/search?term=M001&sort=asc"))));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/payments?sort=oldest")).StatusCode);
    }

    [Fact]
    public async Task A_limit_above_the_maximum_is_capped_at_500()
    {
        await Factory.SeedAsync(db => db.PaymentDetails.AddRange(
            Enumerable.Range(1, 520).Select(id => Payment(id, $"T{id}", "M", 1m, Utc(2024, 1, 1)))));

        var response = await AuthorizedClient().GetAsync("/api/payments?limit=100000");

        Assert.Equal(500, (await ListOf(response)).GetArrayLength());
        Assert.Equal("520", TotalCount(response));
    }

    [Fact]
    public async Task A_page_with_no_payments_is_200_with_an_empty_array_and_a_total()
    {
        var response = await AuthorizedClient().GetAsync("/api/payments?startDate=2023-01-01&endDate=2024-01-01&memberNo=X");

        await AssertEmptyPage(response);
    }

    [Fact]
    public async Task Finds_a_payment_by_transaction_id()
    {
        await Seed();
        var client = AuthorizedClient();

        var found = await JsonOf(await client.GetAsync("/api/payments/T2"));
        Assert.Equal("M002", found.GetProperty("memberNo").GetString());

        var missing = await client.GetAsync("/api/payments/NOPE");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("{\"statusCode\":404,\"message\":\"Payment not found\"}", await RawJson(missing));
    }

    [Fact]
    public async Task Search_matches_member_payment_transaction_paystack_and_option_fields()
    {
        await Seed();
        var client = AuthorizedClient();

        Assert.Equal(["T3", "T1"], Transactions(await ListOf(await client.GetAsync("/api/payments/search?term=M001"))));
        Assert.Equal(["T2"], Transactions(await ListOf(await client.GetAsync("/api/payments/search?term=PS2"))));
        Assert.Equal(["T2"], Transactions(await ListOf(await client.GetAsync("/api/payments/search?term=ARD"))));
        Assert.Equal(["T3", "T2", "T1"], Transactions(await ListOf(await client.GetAsync("/api/payments/search?term=T"))));
    }

    [Fact]
    public async Task Search_with_no_match_is_an_empty_array_and_with_no_term_is_a_400()
    {
        await Seed();
        var client = AuthorizedClient();

        await AssertEmptyPage(await client.GetAsync("/api/payments/search?term=zzz"));

        var noTerm = await client.GetAsync("/api/payments/search");
        Assert.Equal(HttpStatusCode.BadRequest, noTerm.StatusCode);
        Assert.Equal("term is required", (await JsonOf(noTerm)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Search_is_limited_even_when_the_request_gives_no_limit()
    {
        await Factory.SeedAsync(db => db.PaymentDetails.AddRange(
            Enumerable.Range(1, 130).Select(id => Payment(id, $"T{id}", "M001", 1m, Utc(2024, 1, 1)))));
        var client = AuthorizedClient();

        var byDefault = await client.GetAsync("/api/payments/search?term=M001");
        Assert.Equal(100, (await ListOf(byDefault)).GetArrayLength());
        Assert.Equal("130", TotalCount(byDefault));

        Assert.Equal(30, (await ListOf(await client.GetAsync("/api/payments/search?term=M001&page=2"))).GetArrayLength());
        Assert.Equal(5, (await ListOf(await client.GetAsync("/api/payments/search?term=M001&limit=5"))).GetArrayLength());
        Assert.Equal(130, (await ListOf(await client.GetAsync("/api/payments/search?term=M001&limit=100000"))).GetArrayLength());
    }
}

public sealed class OutstandingsApiTests(CibnApiFactory factory) : ApiTestBase(factory)
{
    private Task Seed() => Factory.SeedAsync(db => db.Outstandings.AddRange(
        new Outstanding
        {
            MemberId = 1, TransactionId = "O1", PaymentOption = "BANK", AnnualSub = 3000m, DevLevy = 100.5m, Debt = 0m,
            DatePaid = new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Utc),
        },
        new Outstanding
        {
            MemberId = 2, TransactionId = "O2", PaymentOption = "CARD",
            DatePaid = new DateTime(2024, 4, 1, 0, 0, 0, DateTimeKind.Utc),
        },
        new Outstanding { MemberId = 3, TransactionId = "O3", PaymentOption = "BANK" }));

    private static long[] Members(JsonElement list) => list.EnumerateArray().Select(o => o.GetProperty("memberId").GetInt64()).ToArray();

    [Fact]
    public async Task Requires_a_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/outstandings")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/outstandings/member/1")).StatusCode);
    }

    [Fact]
    public async Task Lists_most_recently_paid_first_with_the_original_property_names()
    {
        await Seed();

        var response = await AuthorizedClient().GetAsync("/api/outstandings");
        var body = await ListOf(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new long[] { 2L, 1L, 3L }, Members(body)); // never-paid (null date) last
        Assert.Equal(
            new[]
            {
                "memberId", "oldNumber", "debt", "DevLevy", "amountPaid", "status", "paymentOption", "datePaid", "transactionId",
                "oldDebt", "oldDevLevy", "creditSurplus", "enabledBy", "arrears", "annualSub", "investiture", "oldArrears",
                "oldArrears30042023", "Induction",
            }.Order(),
            PropertyNames(body[0]).Order());
        Assert.Equal(100.5m, body[1].GetProperty("DevLevy").GetDecimal());
        Assert.Equal(3000, body[1].GetProperty("annualSub").GetInt32());
        Assert.Equal("2024-03-01T00:00:00.000Z", body[1].GetProperty("datePaid").GetString());
    }

    [Fact]
    public async Task Filters_by_member_payment_option_and_transaction()
    {
        await Seed();
        var client = AuthorizedClient();

        Assert.Equal(new long[] { 1L }, Members(await ListOf(await client.GetAsync("/api/outstandings?memberId=1"))));
        Assert.Equal(new long[] { 1L, 3L }, Members(await ListOf(await client.GetAsync("/api/outstandings?paymentOption=BANK"))));
        Assert.Equal(new long[] { 2L }, Members(await ListOf(await client.GetAsync("/api/outstandings?transactionId=O2"))));
        Assert.Equal(new long[] { 2L }, Members(await ListOf(await client.GetAsync("/api/outstandings?limit=1"))));
        Assert.Equal(new long[] { 1L }, Members(await ListOf(await client.GetAsync("/api/outstandings?limit=1&page=2"))));
    }

    [Fact]
    public async Task A_non_numeric_member_id_filter_is_a_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await AuthorizedClient().GetAsync("/api/outstandings?memberId=abc")).StatusCode);
    }

    [Fact]
    public async Task A_page_with_no_outstandings_is_200_with_an_empty_array_and_a_total()
    {
        var client = AuthorizedClient();

        await AssertEmptyPage(await client.GetAsync("/api/outstandings"));

        await Seed();
        await AssertEmptyPage(await client.GetAsync("/api/outstandings?page=3&limit=5"), total: 3);
    }

    [Fact]
    public async Task Finds_one_member_or_404s_with_the_member_id_in_the_message()
    {
        await Seed();
        var client = AuthorizedClient();

        var found = await JsonOf(await client.GetAsync("/api/outstandings/member/1"));
        Assert.Equal("O1", found.GetProperty("transactionId").GetString());

        var missing = await client.GetAsync("/api/outstandings/member/99");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(
            "{\"statusCode\":404,\"message\":\"Outstanding not found for member ID: 99\"}",
            await RawJson(missing));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/outstandings/member/abc")).StatusCode);
    }
}
