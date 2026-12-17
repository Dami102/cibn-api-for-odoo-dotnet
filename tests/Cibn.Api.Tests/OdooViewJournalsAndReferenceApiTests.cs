using System.Net;
using System.Text.Json;
using Cibn.Api.Entities;

namespace Cibn.Api.Tests;

public sealed class MemberOdooViewApiTests(CibnApiFactory factory) : ApiTestBase(factory)
{
    private static DateTime Utc(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    private Task Seed() => Factory.SeedAsync(db => db.MembersOdooView.AddRange(
        new MembersOdooView { MemberId = 1, Surname = "Ade", FirstName = "Bola", Status = "Active", AnnualSub = 3000m, Arrears = 0m, BillingDate = Utc(2024, 5, 1), Dob = Utc(1980, 1, 1) },
        new MembersOdooView { MemberId = 2, Surname = "Eze", FirstName = "Chi", Status = "Active", AnnualSub = 0m, Arrears = 750.25m, BillingDate = Utc(2024, 6, 1) },
        new MembersOdooView { MemberId = 3, Surname = "Musa", FirstName = "Ali", Status = "Dormant", AnnualSub = 0m, Arrears = 0m, BillingDate = Utc(2024, 6, 15) },
        new MembersOdooView { MemberId = 4, Surname = "Obi", FirstName = "Ngozi", Status = "Active", AnnualSub = null, Arrears = 10m, BillingDate = Utc(2024, 7, 1) }));

    private static long[] Ids(JsonElement list, string property = "Memberid") =>
        list.EnumerateArray().Select(m => m.GetProperty(property).GetInt64()).ToArray();

    [Fact]
    public async Task Requires_a_token()
    {
        foreach (var path in new[] { "/api/memberodooview", "/api/memberodooview/member/1", "/api/memberodooview/outstandings" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync(path)).StatusCode);
        }
    }

    // ---- GET /api/memberodooview ---------------------------------------------------------------------------------

    [Fact]
    public async Task Lists_the_view_highest_member_id_first_with_the_views_own_column_names()
    {
        await Seed();

        var body = await JsonOf(await AuthorizedClient().GetAsync("/api/memberodooview"));

        Assert.Equal(new long[] { 4L, 3L, 2L, 1L }, Ids(body));
        Assert.Equal(
            new[]
            {
                "Memberid", "Surname", "Firstname", "OtherName", "gender", "address", "Email", "Mobile", "Category", "Status",
                "dob", "title", "bankName", "RegDate", "YearElected", "Paymentstatus", "Dcountry", "State", "AnnualSub",
                "Arrears", "BillingDate", "memberId", "stateId",
            }.Order(),
            PropertyNames(body[0]).Order());
        Assert.Equal(3000, body[3].GetProperty("AnnualSub").GetInt32());
        Assert.Equal("1980-01-01T00:00:00.000Z", body[3].GetProperty("dob").GetString());
    }

    [Fact]
    public async Task The_member_id_filter_works_and_paging_applies()
    {
        // (The Node version threw "Property memberId was not found" when this filter was used.)
        await Seed();
        var client = AuthorizedClient();

        Assert.Equal(new long[] { 2L }, Ids(await JsonOf(await client.GetAsync("/api/memberodooview?memberId=2"))));
        Assert.Equal(new long[] { 2L, 1L }, Ids(await JsonOf(await client.GetAsync("/api/memberodooview?limit=2&page=2")))); // [4,3] | [2,1]
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/memberodooview?memberId=abc")).StatusCode);
    }

    [Fact]
    public async Task A_page_with_no_view_records_is_200_with_an_empty_array_and_a_total()
    {
        var client = AuthorizedClient();

        var none = await client.GetAsync("/api/memberodooview");
        Assert.Equal(HttpStatusCode.OK, none.StatusCode);
        Assert.Equal("[]", await RawJson(none));
        Assert.Equal("0", TotalCount(none));

        await Seed();
        var beyond = await client.GetAsync("/api/memberodooview?limit=2&page=9");
        Assert.Equal("[]", await RawJson(beyond));
        Assert.Equal("4", TotalCount(beyond));
    }

    // ---- member ID and state fields ------------------------------------------------------------------------------

    private Task SeedWithStateCodes() => Factory.SeedAsync(db =>
    {
        db.MembersOdooView.Add(new MembersOdooView { MemberId = 7, State = "Lagos", AnnualSub = 100m, Arrears = 0m });
        db.MembersOdooView.Add(new MembersOdooView { MemberId = 8, State = "Abuja", AnnualSub = 100m, Arrears = 0m });
        db.Members.Add(new Member { MemberId = 7, Email = "7@x.test", Password = "x", StateId = "LAG" });
        // Member 8 is not in Members, so there is no code to give.
    });

    [Fact]
    public async Task Every_view_endpoint_carries_both_id_spellings_and_both_the_state_name_and_code()
    {
        await SeedWithStateCodes();
        var client = AuthorizedClient();

        var list = await JsonOf(await client.GetAsync("/api/memberodooview"));
        var outstandings = await JsonOf(await client.GetAsync("/api/memberodooview/outstandings"));
        var one = await JsonOf(await client.GetAsync("/api/memberodooview/member/7"));

        foreach (var member in new[] { list[1], outstandings[1], one })
        {
            Assert.Equal(7, member.GetProperty("Memberid").GetInt64());
            Assert.Equal(7, member.GetProperty("memberId").GetInt64()); // a number, not text
            Assert.Equal(JsonValueKind.Number, member.GetProperty("Memberid").ValueKind);
            Assert.Equal("Lagos", member.GetProperty("State").GetString());
            Assert.Equal("LAG", member.GetProperty("stateId").GetString());
        }

        foreach (var member in new[] { list[0], outstandings[0] })
        {
            Assert.Equal(8, member.GetProperty("memberId").GetInt64());
            Assert.Equal("Abuja", member.GetProperty("State").GetString());
            Assert.Equal(JsonValueKind.Null, member.GetProperty("stateId").ValueKind);
        }
    }

    // ---- GET /api/memberodooview/member/{id} ---------------------------------------------------------------------

    [Fact]
    public async Task Returns_one_member_or_404s()
    {
        await Seed();
        var client = AuthorizedClient();

        var found = await JsonOf(await client.GetAsync("/api/memberodooview/member/2"));
        Assert.Equal("Eze", found.GetProperty("Surname").GetString());
        Assert.Equal(750.25m, found.GetProperty("Arrears").GetDecimal());

        var missing = await client.GetAsync("/api/memberodooview/member/99");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(
            "{\"statusCode\":404,\"message\":\"Outstanding not found for member ID: 99\"}",
            await RawJson(missing));
    }

    // ---- GET /api/memberodooview/outstandings --------------------------------------------------------------------

    [Fact]
    public async Task Outstandings_returns_only_members_owing_something_with_amounts_as_products()
    {
        await Seed();

        var body = await JsonOf(await AuthorizedClient().GetAsync("/api/memberodooview/outstandings"));

        Assert.Equal(new long[] { 4L, 2L, 1L }, Ids(body)); // member 3 owes nothing
        var memberTwo = body[1];
        Assert.False(memberTwo.TryGetProperty("AnnualSub", out _)); // folded into products
        Assert.False(memberTwo.TryGetProperty("Arrears", out _));
        Assert.Equal("2024-06-01T00:00:00.000Z", memberTwo.GetProperty("BillingDate").GetString());

        var products = memberTwo.GetProperty("products");
        Assert.Equal(2, products.GetArrayLength());
        Assert.Equal(["id", "keyname", "description", "amount"], PropertyNames(products[0]));
        Assert.Equal((4, "AnnualSub", "Annual Subscription", 0m),
            (products[0].GetProperty("id").GetInt32(), products[0].GetProperty("keyname").GetString()!, products[0].GetProperty("description").GetString()!, products[0].GetProperty("amount").GetDecimal()));
        Assert.Equal((15, "Arrears", "Arrears", 750.25m),
            (products[1].GetProperty("id").GetInt32(), products[1].GetProperty("keyname").GetString()!, products[1].GetProperty("description").GetString()!, products[1].GetProperty("amount").GetDecimal()));
    }

    [Fact]
    public async Task A_missing_amount_is_still_listed_as_a_null_product_like_the_original()
    {
        // JavaScript: `null >= 0` is true, so a NULL AnnualSub stayed in the product list with amount null.
        await Seed();

        var body = await JsonOf(await AuthorizedClient().GetAsync("/api/memberodooview/outstandings?memberId=4"));

        var products = body[0].GetProperty("products");
        Assert.Equal(2, products.GetArrayLength());
        Assert.Equal(JsonValueKind.Null, products[0].GetProperty("amount").ValueKind);
        Assert.Equal(10, products[1].GetProperty("amount").GetInt32());
    }

    [Fact]
    public async Task Outstandings_can_be_limited_to_a_billing_date_range_inclusive_at_both_ends()
    {
        await Seed();
        var client = AuthorizedClient();

        Assert.Equal(new long[] { 2L }, Ids(await JsonOf(await client.GetAsync("/api/memberodooview/outstandings?startDate=2024-06-01&endDate=2024-06-30"))));
        Assert.Equal(new long[] { 2L }, Ids(await JsonOf(await client.GetAsync("/api/memberodooview/outstandings?startDate=2024-06-01&endDate=2024-06-01"))));
        Assert.Equal(new long[] { 4L, 2L }, Ids(await JsonOf(await client.GetAsync("/api/memberodooview/outstandings?startDate=2024-06-01")))); // end = now
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/memberodooview/outstandings?startDate=soon")).StatusCode);
    }

    [Fact]
    public async Task Outstandings_filters_by_member_and_pages()
    {
        await Seed();
        var client = AuthorizedClient();

        Assert.Equal(new long[] { 1L }, Ids(await JsonOf(await client.GetAsync("/api/memberodooview/outstandings?memberId=1"))));
        Assert.Equal(new long[] { 4L }, Ids(await JsonOf(await client.GetAsync("/api/memberodooview/outstandings?limit=1"))));
        Assert.Equal(new long[] { 2L }, Ids(await JsonOf(await client.GetAsync("/api/memberodooview/outstandings?limit=1&page=2"))));
    }

    [Fact]
    public async Task A_page_with_no_outstandings_is_200_with_an_empty_array_and_a_total()
    {
        await Seed();
        var client = AuthorizedClient();

        // Member 3 exists but owes nothing.
        var none = await client.GetAsync("/api/memberodooview/outstandings?memberId=3");
        Assert.Equal(HttpStatusCode.OK, none.StatusCode);
        Assert.Equal("[]", await RawJson(none));
        Assert.Equal("0", TotalCount(none));

        var dated = await client.GetAsync("/api/memberodooview/outstandings?startDate=2020-01-01&endDate=2020-02-01");
        Assert.Equal("[]", await RawJson(dated));

        var beyond = await client.GetAsync("/api/memberodooview/outstandings?limit=1&page=9");
        Assert.Equal("[]", await RawJson(beyond));
        Assert.Equal("3", TotalCount(beyond)); // members 1, 2 and 4 owe something
    }
}

public sealed class JournalsApiTests(CibnApiFactory factory) : ApiTestBase(factory)
{
    private Task Seed() => Factory.SeedJournalAsync(db => db.Journals.AddRange(
        new Journal
        {
            JournalSeqno = "J001", JournalId = "JRN2024001", Dc = "D", PayMethod = "CASH", AccountCode = "AC001",
            JournalDesc = "Membership Payment", PostFlag = "Y", AmountPaid = "50000.00", JournalDate = "2024-01-15",
            MemberNo = "M001", ReceiptNo = "R001", PmtRef = "PMT001", Username = "john.doe",
            CheckDate = "2024-01-16", BankCode = "BNK001", BankId = "B001", BankBranch = "Lagos Main", ChequeType = "REGULAR",
            PmtLoc = "HQ", PmtCat = "DUES", IncomeCode = "INC001", DepositBank = "First Bank", PayStackRef = "PST1",
        },
        new Journal { JournalSeqno = "J002", JournalId = "JRN2024002", Dc = "C", PayMethod = "CHEQUE", PostFlag = "N", MemberNo = "M002", JournalDesc = "Dinner levy", ReceiptNo = "R002" },
        new Journal { JournalSeqno = "J003", JournalId = "JRN2024003", Dc = "D", PayMethod = "CASH", PostFlag = "Y", MemberNo = "M001", PmtRef = "PMT003" }));

    private static string[] Seqnos(JsonElement list) => list.EnumerateArray().Select(j => j.GetProperty("journalSeqno").GetString()!).ToArray();

    [Fact]
    public async Task Lists_journals_in_a_stable_order()
    {
        await Seed();

        var response = await AuthorizedClient().GetAsync("/api/journals");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["J001", "J002", "J003"], Seqnos(await JsonOf(response)));
    }

    [Fact]
    public async Task Every_journal_endpoint_requires_a_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/journals")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/journals/search?term=x")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/journals/J001")).StatusCode);
    }

    [Fact]
    public async Task The_listing_has_the_basic_fields_only()
    {
        await Seed();

        var body = await JsonOf(await AuthorizedClient().GetAsync("/api/journals"));

        Assert.Equal(
            new[]
            {
                "journalSeqno", "journalId", "dc", "payMethod", "accountCode", "journalDesc", "postFlag", "amountPaid",
                "journalDate", "memberNo", "receiptNo", "pmtRef", "username",
            }.Order(),
            PropertyNames(body[0]).Order());
        Assert.Equal("50000.00", body[0].GetProperty("amountPaid").GetString());
    }

    [Fact]
    public async Task Filters_and_pages()
    {
        await Seed();

        Assert.Equal(["J001", "J003"], Seqnos(await JsonOf(await AuthorizedClient().GetAsync("/api/journals?memberNo=M001"))));
        Assert.Equal(["J002"], Seqnos(await JsonOf(await AuthorizedClient().GetAsync("/api/journals?dc=C"))));
        Assert.Equal(["J002"], Seqnos(await JsonOf(await AuthorizedClient().GetAsync("/api/journals?payMethod=CHEQUE"))));
        Assert.Equal(["J001", "J003"], Seqnos(await JsonOf(await AuthorizedClient().GetAsync("/api/journals?postFlag=Y"))));
        Assert.Equal(["J003"], Seqnos(await JsonOf(await AuthorizedClient().GetAsync("/api/journals?journalId=JRN2024003"))));
        Assert.Equal(["J001", "J003"], Seqnos(await JsonOf(await AuthorizedClient().GetAsync("/api/journals?dc=D&payMethod=CASH"))));
        Assert.Equal(["J002"], Seqnos(await JsonOf(await AuthorizedClient().GetAsync("/api/journals?limit=1&page=2"))));
    }

    [Fact]
    public async Task Unsupported_filters_are_ignored_like_in_the_original()
    {
        // searchTerm / startDate / endDate are accepted but, as before, do not narrow the listing.
        await Seed();

        var body = await JsonOf(await AuthorizedClient().GetAsync("/api/journals?searchTerm=zzz&startDate=2030-01-01&endDate=2030-02-01"));

        Assert.Equal(3, body.GetArrayLength());
    }

    [Fact]
    public async Task Empty_listing_is_200_with_an_empty_array_and_a_zero_total()
    {
        var response = await AuthorizedClient().GetAsync("/api/journals?memberNo=nobody");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await RawJson(response));
        Assert.Equal("0", TotalCount(response));
    }

    [Fact]
    public async Task Journals_are_limited_ordered_and_counted()
    {
        await Factory.SeedJournalAsync(db => db.Journals.AddRange(
            Enumerable.Range(1, 520).Reverse().Select(n => new Journal { JournalSeqno = $"J{n:D4}", Dc = "D", JournalDesc = "common" })));
        var client = AuthorizedClient();

        var capped = await client.GetAsync("/api/journals?limit=100000");
        Assert.Equal(500, (await JsonOf(capped)).GetArrayLength());
        Assert.Equal("520", TotalCount(capped));

        var page = await JsonOf(await client.GetAsync("/api/journals?limit=2&page=2"));
        Assert.Equal(["J0003", "J0004"], Seqnos(page));

        var search = await client.GetAsync("/api/journals/search?term=common");
        Assert.Equal(100, (await JsonOf(search)).GetArrayLength()); // no limit given: 100
        Assert.Equal("520", TotalCount(search));
        Assert.Equal(["J0101", "J0102"], Seqnos(await JsonOf(await client.GetAsync("/api/journals/search?term=common&page=2&limit=100&x=1"))).Take(2));
    }

    [Fact]
    public async Task Search_looks_through_id_member_description_receipt_and_reference()
    {
        await Seed();
        var client = AuthorizedClient();

        Assert.Equal(["J002"], Seqnos(await JsonOf(await client.GetAsync("/api/journals/search?term=Dinner"))));
        Assert.Equal(["J001", "J003"], Seqnos(await JsonOf(await client.GetAsync("/api/journals/search?term=M001"))));
        Assert.Equal(["J003"], Seqnos(await JsonOf(await client.GetAsync("/api/journals/search?term=PMT003"))));
        Assert.Equal(["J002"], Seqnos(await JsonOf(await client.GetAsync("/api/journals/search?term=R002"))));
        Assert.Equal(["J001", "J002", "J003"], Seqnos(await JsonOf(await client.GetAsync("/api/journals/search?term=JRN2024"))));

        var none = await client.GetAsync("/api/journals/search?term=zzz");
        Assert.Equal(HttpStatusCode.OK, none.StatusCode);
        Assert.Equal("[]", await RawJson(none));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/journals/search")).StatusCode);
    }

    [Fact]
    public async Task Detail_adds_the_cheque_and_bank_fields()
    {
        await Seed();

        var body = await JsonOf(await AuthorizedClient().GetAsync("/api/journals/J001"));

        Assert.Equal(
            new[]
            {
                "journalSeqno", "journalId", "dc", "payMethod", "accountCode", "journalDesc", "postFlag", "amountPaid",
                "journalDate", "memberNo", "receiptNo", "pmtRef", "username", "checkDate", "bankCode", "bankId", "bankBranch",
                "chequeType", "pmtLoc", "pmtCat", "incomeCode", "depositBank", "payStackRef",
            }.Order(),
            PropertyNames(body).Order());
        Assert.Equal("PST1", body.GetProperty("payStackRef").GetString());
        Assert.Equal("Lagos Main", body.GetProperty("bankBranch").GetString());
    }

    [Fact]
    public async Task Unknown_journal_is_404()
    {
        var response = await AuthorizedClient().GetAsync("/api/journals/NOPE");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("{\"statusCode\":404,\"message\":\"Journal not found\"}", await RawJson(response));
    }

    [Fact]
    public async Task The_search_route_is_not_swallowed_by_the_seqno_route()
    {
        await Seed();

        Assert.Equal(HttpStatusCode.OK, (await AuthorizedClient().GetAsync("/api/journals/search?term=J")).StatusCode);
    }
}

public sealed class ReferenceDataApiTests(CibnApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Payment_categories_are_listed_by_id_with_the_original_names()
    {
        await Factory.SeedAsync(db => db.PaymentCategories.AddRange(
            new PaymentCategory { Id = 4, Description = "Annual Subscription" },
            new PaymentCategory { Id = 1, Description = "Application Form" }));

        var response = await AuthorizedClient().GetAsync("/api/paymentcategory");
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([1, 4], body.EnumerateArray().Select(c => c.GetProperty("id").GetInt32()));
        Assert.Equal(["id", "description"], PropertyNames(body[0]));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/paymentcategory")).StatusCode);
    }

    [Fact]
    public async Task An_empty_category_table_is_an_empty_list_not_a_404()
    {
        var response = await AuthorizedClient().GetAsync("/api/paymentcategory");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await RawJson(response));
    }

    [Fact]
    public async Task Account_codes_are_listed_highest_code_first_with_pascal_case_names()
    {
        await Factory.SeedAsync(db => db.AccountCodes.AddRange(
            new AccountCode { DueCode = 1, ParentCode = "P001", Description = "Membership fees", Division = "Finance" },
            new AccountCode { DueCode = 5, Description = "Levy" },
            new AccountCode { DueCode = 3, Description = "Exams" }));
        var client = AuthorizedClient();

        var body = await JsonOf(await client.GetAsync("/api/accountcode"));
        Assert.Equal([5, 3, 1], body.EnumerateArray().Select(c => c.GetProperty("DueCode").GetInt32()));
        Assert.Equal(["DueCode", "ParentCode", "Description", "Division"], PropertyNames(body[2]));
        Assert.Equal("Membership fees", body[2].GetProperty("Description").GetString());
        Assert.Equal(JsonValueKind.Null, body[0].GetProperty("Division").ValueKind);

        var paged = await JsonOf(await client.GetAsync("/api/accountcode?limit=2&page=2"));
        Assert.Equal([1], paged.EnumerateArray().Select(c => c.GetProperty("DueCode").GetInt32()));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/accountcode")).StatusCode);
    }

    [Fact]
    public async Task No_account_codes_is_200_with_an_empty_array()
    {
        var response = await AuthorizedClient().GetAsync("/api/accountcode?page=2&limit=5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await RawJson(response));
        Assert.Equal("0", TotalCount(response));
    }
}
