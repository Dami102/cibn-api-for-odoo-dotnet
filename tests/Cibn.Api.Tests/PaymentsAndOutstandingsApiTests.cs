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
        var body = JsonDocument.Parse(raw).RootElement;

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

        Assert.Equal(["T3", "T1"], Transactions(await JsonOf(await client.GetAsync("/api/payments?memberNo=M001"))));
        Assert.Equal(["T2"], Transactions(await JsonOf(await client.GetAsync("/api/payments?paymentOption=CARD"))));
        Assert.Equal(["T2"], Transactions(await JsonOf(await client.GetAsync("/api/payments?cYear=2023"))));
        Assert.Equal(["T2"], Transactions(await JsonOf(await client.GetAsync("/api/payments?paymentId=P2"))));
        Assert.Equal(["T1"], Transactions(await JsonOf(await client.GetAsync("/api/payments?payStackRef=PS1"))));
        Assert.Equal(["T1"], Transactions(await JsonOf(await client.GetAsync("/api/payments?memberNo=M001&paymentOption=BANK&cYear=2024&transactionId=T1"))));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/payments?memberNo=M002&paymentOption=BANK")).StatusCode);
    }

    [Fact]
    public async Task Date_range_is_inclusive_at_both_ends_and_dates_without_a_time_mean_utc_midnight()
    {
        await Seed();
        var client = AuthorizedClient();

        // T2 was paid exactly at 2024-02-10T00:00:00Z = the end of the range; T1 on the 15th at 10:30 is inside.
        var range = await JsonOf(await client.GetAsync("/api/payments?startDate=2024-01-15&endDate=2024-02-10"));
        Assert.Equal(["T2", "T1"], Transactions(range));

        var exactBounds = await JsonOf(await client.GetAsync("/api/payments?startDate=2024-02-10T00:00:00Z&endDate=2024-02-10T00:00:00Z"));
        Assert.Equal(["T2"], Transactions(exactBounds));

        // Without an end date, "now" is used.
        var openEnded = await JsonOf(await client.GetAsync("/api/payments?startDate=2024-02-01"));
        Assert.Equal(["T3", "T2"], Transactions(openEnded));

        // An end date on its own is ignored (no start => no date filter).
        var endOnly = await JsonOf(await client.GetAsync("/api/payments?endDate=2020-01-01"));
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

        Assert.Equal(["T3", "T2"], Transactions(await JsonOf(await client.GetAsync("/api/payments?limit=2"))));
        Assert.Equal(["T1"], Transactions(await JsonOf(await client.GetAsync("/api/payments?limit=2&page=2"))));
    }

    [Fact]
    public async Task Empty_result_message_lists_the_supplied_criteria_in_the_original_order()
    {
        var client = AuthorizedClient();

        var explicitDates = await client.GetAsync(
            "/api/payments?startDate=2023-01-01&endDate=2024-01-01&memberNo=X&cYear=1999&payStackRef=Z&paymentId=Q");
        Assert.Equal(HttpStatusCode.NotFound, explicitDates.StatusCode);
        Assert.Equal(
            "No payments found matching criteria: endDate: 2024-01-01, memberNo: X, paymentId: Q, cYear: 1999, payStackRef: Z, startDate: 2023-01-01",
            (await JsonOf(explicitDates)).GetProperty("message").GetString());

        // endDate defaults to "now" and an absent startDate prints as empty, exactly like the original.
        var defaults = await JsonOf(await client.GetAsync("/api/payments?memberNo=NOPE"));
        Assert.Matches(
            @"^No payments found matching criteria: endDate: \d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z, memberNo: NOPE, startDate: $",
            defaults.GetProperty("message").GetString());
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

        Assert.Equal(["T3", "T1"], Transactions(await JsonOf(await client.GetAsync("/api/payments/search?term=M001"))));
        Assert.Equal(["T2"], Transactions(await JsonOf(await client.GetAsync("/api/payments/search?term=PS2"))));
        Assert.Equal(["T2"], Transactions(await JsonOf(await client.GetAsync("/api/payments/search?term=ARD"))));
        Assert.Equal(["T3", "T2", "T1"], Transactions(await JsonOf(await client.GetAsync("/api/payments/search?term=T"))));
    }

    [Fact]
    public async Task Search_misses_explain_themselves()
    {
        await Seed();
        var client = AuthorizedClient();

        var noMatch = await client.GetAsync("/api/payments/search?term=zzz");
        Assert.Equal(HttpStatusCode.NotFound, noMatch.StatusCode);
        Assert.Equal("No payments found matching search term: \"zzz\"", (await JsonOf(noMatch)).GetProperty("message").GetString());

        var noTerm = await client.GetAsync("/api/payments/search");
        Assert.Equal("No payments found - search term is required", (await JsonOf(noTerm)).GetProperty("message").GetString());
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
        var body = await JsonOf(response);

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

        Assert.Equal(new long[] { 1L }, Members(await JsonOf(await client.GetAsync("/api/outstandings?memberId=1"))));
        Assert.Equal(new long[] { 1L, 3L }, Members(await JsonOf(await client.GetAsync("/api/outstandings?paymentOption=BANK"))));
        Assert.Equal(new long[] { 2L }, Members(await JsonOf(await client.GetAsync("/api/outstandings?transactionId=O2"))));
        Assert.Equal(new long[] { 2L }, Members(await JsonOf(await client.GetAsync("/api/outstandings?limit=1"))));
        Assert.Equal(new long[] { 1L }, Members(await JsonOf(await client.GetAsync("/api/outstandings?limit=1&page=2"))));
    }

    [Fact]
    public async Task A_non_numeric_member_id_filter_is_a_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await AuthorizedClient().GetAsync("/api/outstandings?memberId=abc")).StatusCode);
    }

    [Fact]
    public async Task Empty_result_messages()
    {
        var client = AuthorizedClient();

        var none = await JsonOf(await client.GetAsync("/api/outstandings"));
        Assert.Equal("No Outstandings found (page: 1, limit: 10)", none.GetProperty("message").GetString());

        var paged = await JsonOf(await client.GetAsync("/api/outstandings?page=3&limit=5"));
        Assert.Equal("No Outstandings found (page: 3, limit: 5)", paged.GetProperty("message").GetString());

        var filtered = await JsonOf(await client.GetAsync("/api/outstandings?memberId=77&paymentOption=X"));
        Assert.Equal(
            "No Outstandings found matching criteria: memberId: 77, paymentOption: X",
            filtered.GetProperty("message").GetString());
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
