using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cibn.Api.Entities;
using Cibn.Api.Infrastructure.Json;

namespace Cibn.Api.Tests;

/// <summary>
/// <c>/api/validate</c> and <c>/api/notification</c>: the encrypted eBills integration. Request payloads travel in the
/// <c>hash</c> header, authentication is the base64 biller name plus the daily signature, and every response body
/// (successes and errors alike) is an AES-encrypted string.
/// </summary>
public sealed class EbillsApiTests(CibnApiFactory factory) : ApiTestBase(factory)
{
    private const string EncryptedContentType = "text/html; charset=utf-8";

    private Task SeedMember(int id = 102637, decimal? annualSub = 3000m, decimal? arrears = 500m) =>
        Factory.SeedAsync(db => db.MembersOdooView.Add(
            new MembersOdooView { MemberId = id, Surname = "Doe", AnnualSub = annualSub, Arrears = arrears }));

    private static object ValidationPayload(
        object? membershipNo = null,
        string product = "Annual Subscription",
        double amount = 3000,
        bool includeMembershipNo = true)
    {
        var parameters = new Dictionary<string, object?> { ["Phone"] = "08012345678" };
        if (includeMembershipNo)
        {
            parameters["Membership No"] = membershipNo ?? "102637";
        }

        return new Dictionary<string, object?>
        {
            ["SourceBankCode"] = "999990",
            ["ProductName"] = product,
            ["Amount"] = amount,
            ["Params"] = parameters,
        };
    }

    private async Task<HttpRequestMessage> Signed(
        HttpMethod method,
        string path,
        object? payload = null,
        string? hashOverride = null,
        string? authorizationOverride = null,
        string? signatureOverride = null,
        bool omitHash = false)
    {
        var request = new HttpRequestMessage(method, path);
        if (!omitHash)
        {
            var hash = hashOverride ?? await Factory.Keys.EncryptAsync(JsonSerializer.Serialize(payload, CibnJson.Payload));
            request.Headers.TryAddWithoutValidation("hash", hash);
        }

        // The Authorization header is the bare base64 string: no "Bearer"/"Basic" prefix.
        request.Headers.TryAddWithoutValidation(
            "Authorization",
            authorizationOverride ?? Convert.ToBase64String(Encoding.UTF8.GetBytes(CibnApiFactory.BillerName)));
        request.Headers.TryAddWithoutValidation("signature", signatureOverride ?? await Factory.Keys.GenerateSignatureAsync());
        request.Headers.TryAddWithoutValidation("signature_meth", "SHA256");
        return request;
    }

    private async Task<JsonElement> DecryptBody(HttpResponseMessage response)
    {
        var encrypted = await response.Content.ReadAsStringAsync();
        Assert.Matches("^[0-9a-f]+$", encrypted); // lowercase hex, nothing else
        return JsonDocument.Parse(await Factory.Keys.DecryptAsync(encrypted)).RootElement;
    }

    // ---- POST /api/validate --------------------------------------------------------------------------------------

    [Fact]
    public async Task A_valid_request_succeeds_with_an_encrypted_echo_of_the_params()
    {
        await SeedMember();

        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", ValidationPayload()));
        var raw = await Factory.Keys.DecryptAsync(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(EncryptedContentType, response.Content.Headers.ContentType?.ToString());
        Assert.Equal(
            """{"Message":"Success","Amount":3000,"HasError":false,"Params":{"Phone":"08012345678","Membership No":"102637"},"ErrorMessages":[]}""",
            raw);
    }

    [Fact]
    public async Task The_trailing_slash_form_used_by_the_bank_works_too()
    {
        await SeedMember();

        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate/", ValidationPayload()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_numeric_membership_number_is_accepted_like_javascript_Number()
    {
        await SeedMember();

        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(membershipNo: 102637)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Only_the_product_being_paid_for_is_checked_against_the_member()
    {
        await SeedMember(annualSub: 3000m, arrears: 500m);

        // Any amount is fine for products other than "Annual Subscription" and "Arrears".
        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(product: "Syllabus", amount: 1)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Arrears_with_the_matching_amount_succeeds()
    {
        await SeedMember(arrears: 500.5m);

        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(product: "Arrears", amount: 500.5)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Annual_subscription_amount_mismatch_is_402_with_the_original_misspelled_message()
    {
        await SeedMember(annualSub: 3000m);

        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(amount: 2999)));
        var body = await DecryptBody(response);

        Assert.Equal(HttpStatusCode.PaymentRequired, response.StatusCode);
        Assert.Equal(EncryptedContentType, response.Content.Headers.ContentType?.ToString());
        Assert.False(body.GetProperty("HasError").GetBoolean()); // yes: false, as the original sent
        Assert.Equal("Subscription Amoount Mismatch", body.GetProperty("Message").GetString());
        Assert.Equal(["The Annual Subscription amount does not match"], body.GetProperty("ErrorMessages").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(JsonValueKind.Null, body.GetProperty("Amount").ValueKind);
        Assert.Equal("102637", body.GetProperty("Params").GetProperty("Membership No").GetString());
    }

    [Fact]
    public async Task Arrears_amount_mismatch_is_403()
    {
        await SeedMember(arrears: 500m);

        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(product: "Arrears", amount: 1)));
        var body = await DecryptBody(response);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Arrears Amount Mismatch", body.GetProperty("Message").GetString());
        Assert.Equal(["The Arrears amount does not match"], body.GetProperty("ErrorMessages").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task A_member_without_an_amount_never_matches_a_requested_amount()
    {
        await SeedMember(annualSub: null);

        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", ValidationPayload()));

        Assert.Equal(HttpStatusCode.PaymentRequired, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_member_is_401_invalid_member_id_with_params_echoed()
    {
        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(membershipNo: "999")));
        var body = await DecryptBody(response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Invalid Member ID", body.GetProperty("Message").GetString());
        Assert.Equal(["Member ID must be valid"], body.GetProperty("ErrorMessages").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("08012345678", body.GetProperty("Params").GetProperty("Phone").GetString());
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("12 34")]
    public async Task A_non_numeric_membership_number_is_401_with_the_original_ungrammatical_message(string membershipNo)
    {
        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(membershipNo: membershipNo)));
        var body = await DecryptBody(response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Invalid Member ID", body.GetProperty("Message").GetString());
        Assert.Equal(["Member ID must valid"], body.GetProperty("ErrorMessages").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task A_missing_membership_number_is_treated_as_not_a_number()
    {
        var response = await Client.SendAsync(
            await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(includeMembershipNo: false)));
        var body = await DecryptBody(response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(["Member ID must valid"], body.GetProperty("ErrorMessages").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task An_empty_membership_number_is_zero_in_javascript_so_it_is_just_an_unknown_member()
    {
        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(membershipNo: "")));
        var body = await DecryptBody(response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(["Member ID must be valid"], body.GetProperty("ErrorMessages").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task A_request_without_the_hash_header_is_400_empty_body_in_plain_text()
    {
        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", omitHash: true));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Empty Body", await RawJson(response));
        Assert.Equal(EncryptedContentType, response.Content.Headers.ContentType?.ToString());
    }

    [Fact]
    public async Task A_hash_that_cannot_be_decrypted_is_a_plain_json_500()
    {
        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/validate", hashOverride: "00ff00ff00ff00ff00ff00ff00ff00ff"));
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(500, body.GetProperty("statusCode").GetInt32());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("message").GetString()));
    }

    // ---- signature validation ------------------------------------------------------------------------------------

    [Fact]
    public async Task A_wrong_authorization_header_is_401_invalid_biller_information_encrypted()
    {
        var response = await Client.SendAsync(
            await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(), authorizationOverride: "d3Jvbmc="));
        var body = await DecryptBody(response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Invalid Biller Information", body.GetProperty("Message").GetString());
        Assert.Equal(["Invalid Information"], body.GetProperty("ErrorMessages").EnumerateArray().Select(e => e.GetString()));
        Assert.False(body.GetProperty("HasError").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("Amount").ValueKind);
        Assert.False(body.TryGetProperty("Params", out _)); // omitted, like an undefined property
    }

    [Fact]
    public async Task A_bearer_prefixed_authorization_header_is_not_accepted()
    {
        var plain = Convert.ToBase64String(Encoding.UTF8.GetBytes(CibnApiFactory.BillerName));

        var response = await Client.SendAsync(
            await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(), authorizationOverride: $"Bearer {plain}"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_wrong_signature_is_401_signature_mismatch()
    {
        var response = await Client.SendAsync(
            await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(), signatureOverride: new string('0', 64)));
        var body = await DecryptBody(response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Invalid Signature", body.GetProperty("Message").GetString());
        Assert.Equal(["Signature mismatch"], body.GetProperty("ErrorMessages").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Yesterdays_signature_is_rejected()
    {
        var yesterday = Convert.ToHexStringLower(SHA256.HashData(
            Encoding.UTF8.GetBytes(DateTime.UtcNow.AddDays(-1).ToString("yyyyMMdd") + NodeVectors.AesSecret)));

        var response = await Client.SendAsync(
            await Signed(HttpMethod.Post, "/api/validate", ValidationPayload(), signatureOverride: yesterday));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Missing_credentials_are_rejected_before_the_payload_is_even_looked_at()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/validate");

        var response = await Client.SendAsync(request);
        var body = await DecryptBody(response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Invalid Biller Information", body.GetProperty("Message").GetString());
    }

    // ---- GET /api/validate (sample generator) --------------------------------------------------------------------

    [Fact]
    public async Task The_sample_endpoint_returns_an_encrypted_request_plus_matching_headers()
    {
        var response = await Client.GetAsync("/api/validate");
        var body = await JsonOf(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["encryptedData", "hmac", "signature", "expectedAuth"], PropertyNames(body));

        var encrypted = body.GetProperty("encryptedData").GetString()!;
        Assert.Equal(
            """{"SourceBankCode":"999990","SourceBankName":"ebillsBank","InstitutionCode":"999998","ChannelCode":"6","BillerId":"7a2e5f59-088c-1520-fe3d-3a1d672f503a","BillerName":"The Chartered Institute of Bankers of Nigeria","ProductID":"83f026d2-45ed-d88e-1bcb-3a1d673729f2","ProductName":"Annual Subscription","Amount":3000,"ValidationEndpoint":"https://cibn-api-for-odoo.onrender.com/api/validate/","Params":{"Membership No":"102637"}}""",
            await Factory.Keys.DecryptAsync(encrypted));
        Assert.Equal(await Factory.Keys.GenerateHmacSignatureAsync(encrypted), body.GetProperty("hmac").GetString());
        Assert.Equal(await Factory.Keys.GenerateSignatureAsync(), body.GetProperty("signature").GetString());
        Assert.Equal(Convert.ToBase64String(Encoding.UTF8.GetBytes(CibnApiFactory.BillerName)), body.GetProperty("expectedAuth").GetString());
    }

    [Fact]
    public async Task The_sample_output_can_be_fed_straight_back_into_the_validation_endpoint()
    {
        await SeedMember(id: 102637, annualSub: 3000m);
        var sample = await JsonOf(await Client.GetAsync("/api/validate"));

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/validate/");
        request.Headers.TryAddWithoutValidation("hash", sample.GetProperty("encryptedData").GetString());
        request.Headers.TryAddWithoutValidation("Authorization", sample.GetProperty("expectedAuth").GetString());
        request.Headers.TryAddWithoutValidation("signature", sample.GetProperty("signature").GetString());
        var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Success", (await DecryptBody(response)).GetProperty("Message").GetString());
    }

    // ---- POST /api/notification ----------------------------------------------------------------------------------

    private static readonly object NotificationPayload = new Dictionary<string, object?>
    {
        ["SessionId"] = "852014-8EC0-632-7C98-39-63215a58",
        ["Amount"] = 100,
        ["BillerName"] = "Biller_Name",
        ["Params"] = new Dictionary<string, object?> { ["ReferenceNumber"] = "192036198284", ["Phone"] = "1234566", ["Custom"] = true },
    };

    [Fact]
    public async Task A_notification_is_acknowledged_with_an_encrypted_success()
    {
        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/notification", NotificationPayload));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(EncryptedContentType, response.Content.Headers.ContentType?.ToString());
        Assert.Equal(
            """{"Message":"Success","HasError":false,"ErrorMessages":[]}""",
            await Factory.Keys.DecryptAsync(await response.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task A_notification_without_data_is_an_encrypted_400()
    {
        var response = await Client.SendAsync(await Signed(HttpMethod.Post, "/api/notification", omitHash: true));
        var body = await DecryptBody(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("No data received", body.GetProperty("Message").GetString());
        Assert.Equal(["Data not sent"], body.GetProperty("ErrorMessages").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task A_notification_with_a_bad_signature_is_401()
    {
        var response = await Client.SendAsync(
            await Signed(HttpMethod.Post, "/api/notification", NotificationPayload, signatureOverride: "nope"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Invalid Signature", (await DecryptBody(response)).GetProperty("Message").GetString());
    }

    [Fact]
    public async Task There_is_no_get_endpoint_on_notification()
    {
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await Client.GetAsync("/api/notification")).StatusCode);
    }

    // ---- POST /api/reset -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Reset_generates_new_keys_publishes_them_to_ftp_and_emails_them()
    {
        var signatureBefore = await Factory.Keys.GenerateSignatureAsync();

        var response = await Client.PostAsync("/api/reset", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{\"message\":\"Keys reset link sent to email\"}", await RawJson(response));

        var upload = Assert.Single(Factory.Ftp.Writes);
        Assert.Equal("/httpdocs/api/ebills/keys.json", upload.Path);
        var published = JsonDocument.Parse(upload.Content).RootElement;

        var (to, emailed) = Assert.Single(Factory.Email.Sent);
        Assert.Equal(CibnApiFactory.MailTo, to);
        Assert.Equal(published.GetProperty("AES_SECRET").GetString(), emailed.AesSecret);
        Assert.Equal(published.GetProperty("AES_IV").GetString(), emailed.AesIv);
        Assert.NotEqual(NodeVectors.AesSecret, emailed.AesSecret);

        // The running app switched to the new keys immediately.
        Assert.NotEqual(signatureBefore, await Factory.Keys.GenerateSignatureAsync());
    }
}
