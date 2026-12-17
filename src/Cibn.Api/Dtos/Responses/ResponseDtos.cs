using System.Text.Json.Serialization;

namespace Cibn.Api.Dtos.Responses;

/// <summary>Standard error body: <c>{ statusCode, message, details? }</c>. <c>details</c> is omitted when null.</summary>
public class ErrorResponseDto(int statusCode, string message, object? details = null)
{
    public int StatusCode { get; } = statusCode;
    public string Message { get; } = message;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Details { get; } = details;
}

// ---- Members -------------------------------------------------------------------------------------------------

public class BaseMemberDto
{
    public long MemberId { get; set; }
    public string? Title { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string? Status { get; set; }
    public string? PaymentStatus { get; set; }
    public string? BankName { get; set; }

    /// <summary>The state name, read from the Odoo view; <c>null</c> when the view has no row for the member.</summary>
    public string? State { get; set; }

    public string? Country { get; set; }
    public string? Gender { get; set; }
    public string? Address { get; set; }
    public string? StateId { get; set; }
    public string? PresentPosition { get; set; }
    public string? OfficePhone { get; set; }
    public string? Telephone { get; set; }
    public short? InstitutionStatus { get; set; }
    public DateTime? Dob { get; set; }
}

public class MemberResponseDto : BaseMemberDto
{
    /// <summary>Same value as <c>memberId</c>, spelled as in /api/memberodooview.</summary>
    [JsonPropertyName("Memberid")] public long MemberIdAlias => MemberId;

    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }

    /// <summary>Maps to <c>CIBNBranch</c>.</summary>
    public string? Branch { get; set; }

    public string? Zone { get; set; }
}

public class MemberDetailedResponseDto : MemberResponseDto
{
    public string? OfficeEmail { get; set; }
    public string? Nin { get; set; }
    public string? ExamStage { get; set; }
    public DateTime? RegDate { get; set; }
    public string? Department { get; set; }
    public DateTime? McibYear { get; set; }
    public DateTime? FcibYear { get; set; }
    public DateTime? HcibYear { get; set; }
}

/// <summary>Response of <c>POST /api/auth/login</c> and <c>POST /api/auth/refresh-token</c>.</summary>
public class LoginResponseDto
{
    public long MemberId { get; set; }
    public string? Title { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
}

/// <summary>Response of <c>POST /api/auth/register</c>.</summary>
public class RegisterResponseDto
{
    public long MemberId { get; set; }
    public string Email { get; set; } = string.Empty;
}

// ---- Journals ------------------------------------------------------------------------------------------------

public class BaseJournalDto
{
    public string JournalSeqno { get; set; } = string.Empty;
    public string? JournalId { get; set; }
    public string Dc { get; set; } = string.Empty;
    public string? PayMethod { get; set; }
    public string? AccountCode { get; set; }
    public string? JournalDesc { get; set; }
    public string? PostFlag { get; set; }
    public string? AmountPaid { get; set; }
    public string? JournalDate { get; set; }
    public string? MemberNo { get; set; }
    public string? ReceiptNo { get; set; }
    public string? PmtRef { get; set; }
    public string? Username { get; set; }
}

public class JournalResponseDto : BaseJournalDto;

public class JournalDetailedResponseDto : JournalResponseDto
{
    public string? CheckDate { get; set; }
    public string? BankCode { get; set; }
    public string? BankId { get; set; }
    public string? BankBranch { get; set; }
    public string? ChequeType { get; set; }
    public string? PmtLoc { get; set; }
    public string? PmtCat { get; set; }
    public string? IncomeCode { get; set; }
    public string? DepositBank { get; set; }
    public string? PayStackRef { get; set; }
}

// ---- Payments ------------------------------------------------------------------------------------------------

public class PaymentResponseDto
{
    public int Id { get; set; }
    public string? MemberNo { get; set; }
    public string? PaymentId { get; set; }
    public decimal? Amount { get; set; }
    public string? CYear { get; set; }
    public string? PaymentOption { get; set; }
    public DateTime? DatePaid { get; set; }
    public string TransactionId { get; set; } = string.Empty;
    public string? PayStackRef { get; set; }
}

/// <summary>Odoo-shaped payment (snake_case). Declared in the original as a future target shape; not used by any endpoint yet.</summary>
public class PaymentResDto
{
    /// <summary>MemberNo</summary>
    [JsonPropertyName("partner_id")] public string? PartnerId { get; set; }

    /// <summary>Amount</summary>
    [JsonPropertyName("amount_total")] public decimal AmountTotal { get; set; }

    /// <summary>TransactionID</summary>
    [JsonPropertyName("payment_reference")] public string? PaymentReference { get; set; }

    /// <summary>PaymentID</summary>
    [JsonPropertyName("product_id")] public string? ProductId { get; set; }

    /// <summary>DatePaid</summary>
    [JsonPropertyName("invoice_date")] public DateTime? InvoiceDate { get; set; }
}

// ---- Account codes -------------------------------------------------------------------------------------------

/// <summary>Camel-cased account code shape from the original contract. Not used by any endpoint (the API returns the entity).</summary>
public class AccountCodeResponseDto
{
    public int DueCode { get; set; }
    public string? ParentCode { get; set; }
    public string? Description { get; set; }
    public string? Division { get; set; }
}

// ---- Member Odoo view ----------------------------------------------------------------------------------------

public class OutstandingProductDto
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("keyname")] public string KeyName { get; set; } = string.Empty;
    [JsonPropertyName("description")] public string Description { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal? Amount { get; set; }
}

/// <summary>
/// A member from <c>vw_membersODO</c> with the amounts owed folded into a <c>products</c> list.
/// JSON names intentionally match the view's original column casing.
/// </summary>
public class VwOutstandingsDto
{
    [JsonPropertyName("Memberid")] public int MemberId { get; set; }
    [JsonPropertyName("Surname")] public string? Surname { get; set; }
    [JsonPropertyName("Firstname")] public string? FirstName { get; set; }
    [JsonPropertyName("OtherName")] public string? OtherName { get; set; }
    [JsonPropertyName("gender")] public string? Gender { get; set; }
    [JsonPropertyName("address")] public string? Address { get; set; }
    [JsonPropertyName("Email")] public string? Email { get; set; }
    [JsonPropertyName("Mobile")] public string? Mobile { get; set; }
    [JsonPropertyName("Category")] public string? Category { get; set; }
    [JsonPropertyName("Status")] public string? Status { get; set; }
    [JsonPropertyName("dob")] public DateTime? Dob { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("bankName")] public string? BankName { get; set; }
    [JsonPropertyName("RegDate")] public DateTime? RegDate { get; set; }
    [JsonPropertyName("YearElected")] public DateTime? YearElected { get; set; }
    [JsonPropertyName("Paymentstatus")] public string? PaymentStatus { get; set; }
    [JsonPropertyName("Dcountry")] public string? DCountry { get; set; }
    [JsonPropertyName("State")] public string? State { get; set; }
    [JsonPropertyName("stateId")] public string? StateId { get; set; }
    [JsonPropertyName("memberId")] public int MemberIdAlias => MemberId;
    [JsonPropertyName("BillingDate")] public DateTime? BillingDate { get; set; }
    [JsonPropertyName("products")] public List<OutstandingProductDto> Products { get; set; } = [];
}
