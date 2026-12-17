using System.Text.Json;
using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;
using Cibn.Api.Infrastructure.Json;
using Cibn.Api.Infrastructure.Mail;
using Cibn.Api.Services;

namespace Cibn.Api.Tests;

public sealed class SerializationTests
{
    private static string Api<T>(T value) => JsonSerializer.Serialize(value, CibnJson.Api);

    [Fact]
    public void Dates_are_written_like_javascript_toISOString()
    {
        Assert.Equal("\"2024-01-15T10:30:00.000Z\"", Api(new DateTime(2024, 1, 15, 10, 30, 0, DateTimeKind.Unspecified)));
        Assert.Equal("\"2024-01-15T10:30:00.000Z\"", Api(new DateTime(2024, 1, 15, 10, 30, 0, DateTimeKind.Utc)));
        Assert.Equal("\"2024-01-15T10:30:00.123Z\"", Api(new DateTime(2024, 1, 15, 10, 30, 0, 123, DateTimeKind.Utc)));
        Assert.Equal("null", Api((DateTime?)null));
    }

    [Fact]
    public void Dates_with_an_offset_are_normalised_to_utc_when_read()
    {
        var parsed = JsonSerializer.Deserialize<DateTime>("\"2024-01-15T12:30:00+02:00\"", CibnJson.Api);

        Assert.Equal(new DateTime(2024, 1, 15, 10, 30, 0, DateTimeKind.Utc), parsed);
        Assert.Equal(DateTimeKind.Utc, parsed.Kind);
    }

    [Theory]
    [InlineData("5000.00", "5000")]
    [InlineData("12.50", "12.5")]
    [InlineData("0.00", "0")]
    [InlineData("1234567.891", "1234567.891")]
    public void Decimals_are_written_without_trailing_zeros(string stored, string json)
    {
        Assert.Equal(json, Api(decimal.Parse(stored, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void Non_ascii_and_html_characters_are_not_escaped()
    {
        Assert.Equal("\"+234 Ọlá <b> & é\"", Api("+234 Ọlá <b> & é"));
    }

    [Fact]
    public void Error_details_are_omitted_when_absent_like_an_undefined_javascript_property()
    {
        Assert.Equal("{\"statusCode\":404,\"message\":\"nope\"}", Api(new ErrorResponseDto(404, "nope")));
        Assert.Equal(
            "{\"statusCode\":400,\"message\":\"bad\",\"details\":[\"x\"]}",
            Api(new ErrorResponseDto(400, "bad", new[] { "x" })));
    }

    [Fact]
    public void Entities_returned_directly_keep_the_original_mixed_case_property_names()
    {
        var accountCode = JsonDocument.Parse(Api(new AccountCode { DueCode = 7, ParentCode = "P", Description = "D", Division = "V" }));
        Assert.Equal(["DueCode", "ParentCode", "Description", "Division"], Names(accountCode));

        var outstanding = JsonDocument.Parse(Api(new Outstanding()));
        Assert.Equal(
            [
                "memberId", "oldNumber", "debt", "DevLevy", "amountPaid", "status", "paymentOption", "datePaid",
                "transactionId", "oldDebt", "oldDevLevy", "creditSurplus", "enabledBy", "arrears", "annualSub",
                "investiture", "oldArrears", "oldArrears30042023", "Induction",
            ],
            Names(outstanding));

        var view = JsonDocument.Parse(Api(new MembersOdooView()));
        Assert.Equal(
            [
                "Memberid", "Surname", "Firstname", "OtherName", "gender", "address", "Email", "Mobile", "Category",
                "Status", "dob", "title", "bankName", "RegDate", "YearElected", "Paymentstatus", "Dcountry", "State",
                "AnnualSub", "Arrears", "BillingDate", "memberId", "stateId",
            ],
            Names(view));

        Assert.Equal(["id", "description"], Names(JsonDocument.Parse(Api(new PaymentCategory()))));
    }

    [Fact]
    public void Member_responses_carry_both_id_spellings_and_both_state_fields()
    {
        var json = JsonDocument.Parse(Api(new MemberResponseDto { MemberId = 1, Email = "a@b.c", FullName = "A B", StateId = "LAG", State = "Lagos" }));

        Assert.Contains("memberId", Names(json));
        Assert.Contains("Memberid", Names(json));
        Assert.Contains("stateId", Names(json));
        Assert.Contains("state", Names(json));
        Assert.Contains("branch", Names(json));
        Assert.Contains("phoneNumber", Names(json));
        Assert.Equal(1, json.RootElement.GetProperty("Memberid").GetInt64());
    }

    [Fact]
    public void The_detailed_member_and_the_odoo_outstanding_also_carry_both_spellings()
    {
        var detailed = JsonDocument.Parse(Api(new MemberDetailedResponseDto { MemberId = 2, Email = "a@b.c" }));
        Assert.Equal(2, detailed.RootElement.GetProperty("Memberid").GetInt64());
        Assert.Equal(2, detailed.RootElement.GetProperty("memberId").GetInt64());

        var outstanding = JsonDocument.Parse(Api(new VwOutstandingsDto { MemberId = 3, State = "Lagos", StateId = "LAG" }));
        Assert.Equal(3, outstanding.RootElement.GetProperty("Memberid").GetInt64());
        Assert.Equal(3, outstanding.RootElement.GetProperty("memberId").GetInt64());
        Assert.Equal("LAG", outstanding.RootElement.GetProperty("stateId").GetString());
    }

    [Fact]
    public void Login_response_has_exactly_the_five_documented_fields()
    {
        var json = JsonDocument.Parse(Api(new LoginResponseDto { MemberId = 1, Email = "a@b.c", Token = "t", RefreshToken = "r" }));

        Assert.Equal(["memberId", "title", "email", "token", "refreshToken"], Names(json));
    }

    [Fact]
    public void Ebills_payloads_keep_their_pascal_case_names()
    {
        var json = JsonSerializer.Serialize(
            new ValidationResponsePayload { Message = "Success", Amount = 3000, ErrorMessages = [] },
            CibnJson.Payload);

        Assert.Equal(
            "{\"Message\":\"Success\",\"Amount\":3000,\"HasError\":false,\"Params\":{},\"ErrorMessages\":[]}",
            json);
    }

    [Fact]
    public void Validation_request_params_survive_a_round_trip_untouched()
    {
        const string body = """{"Amount":"3000.5","Params":{"Membership No":102637,"Phone":"0801","Extra":{"a":[1,2]}},"ProductName":"Arrears"}""";

        var request = JsonSerializer.Deserialize<ValidationRequestPayload>(body, CibnJson.Payload)!;

        Assert.Equal(3000.5, request.Amount); // numeric strings are tolerated
        Assert.Equal("Arrears", request.ProductName);
        Assert.Equal(
            """{"Membership No":102637,"Phone":"0801","Extra":{"a":[1,2]}}""",
            JsonSerializer.Serialize(request.Params, CibnJson.Payload));
    }

    [Fact]
    public void Product_table_keeps_the_original_order_and_ids()
    {
        var all = ProductFields.All;

        Assert.Equal(49, all.Count); // verified identical to the original PRODUCT_FIELDS (order, ids, keys, descriptions)
        Assert.Equal(4, all.Single(p => p.Key == "AnnualSub").Id);
        Assert.Equal(15, all.Single(p => p.Key == "Arrears").Id);
        Assert.Equal(all.Select(p => p.Id).Distinct().Count(), all.Count); // ids are unique
        Assert.Equal("LateExaminationRegistrationFee", all[11].Key); // id 16 sits between 11 and 13, as in the original
        Assert.Equal(16, all[11].Id);
        Assert.Equal("TieScarf", all[24].Key); // id 39 sits between 25 and 27
    }

    [Fact]
    public void Full_name_skips_missing_parts_instead_of_printing_null()
    {
        Assert.Equal("Doe John K.", CibnMemberService.FullName("Doe", "John", "K."));
        Assert.Equal("Doe John", CibnMemberService.FullName("Doe", "John", null));
        Assert.Equal("Doe", CibnMemberService.FullName("Doe", " ", null));
        Assert.Equal("", CibnMemberService.FullName(null, null, null));
    }

    [Fact]
    public void Key_email_contains_the_keys_the_date_and_the_year()
    {
        var html = EmailTemplates.GenerateKeyEmail("Ada <Admin>", "IV-1234567890AB", "SECRET-0987654321", new DateTime(2026, 12, 13));

        Assert.Contains("Hi Ada &lt;Admin&gt;,", html); // recipient names are HTML-encoded
        Assert.Contains("<strong>12/13/2026</strong>", html);
        Assert.Contains("<div class=\"key-box\"><strong>IV-1234567890AB</strong></div>", html);
        Assert.Contains("<div class=\"key-box\"><strong>SECRET-0987654321</strong></div>", html);
        Assert.Contains("© 2026 SecureKey System. All rights reserved.", html);
        Assert.Contains("font-family: 'Segoe UI'", html); // CSS braces survive the template
        Assert.Contains("Hi there,", EmailTemplates.GenerateKeyEmail("", "iv", "secret"));
    }

    private static string[] Names(JsonDocument document) =>
        document.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
}
