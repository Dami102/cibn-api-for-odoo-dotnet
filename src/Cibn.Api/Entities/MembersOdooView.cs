using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Entities;

/// <summary>
/// Maps the read-only SQL view <c>vw_membersODO</c>.
/// <para>
/// Returned to API clients as-is, and the original API emitted the view's column names with their original
/// (inconsistent) casing, so every JSON name is pinned explicitly below.
/// </para>
/// <para>
/// The view is mapped with <c>Memberid</c> as a nominal key so it can be seeded in tests; every read goes through
/// <c>AsNoTracking()</c>, so a non-unique key in the real view is harmless.
/// </para>
/// </summary>
public class MembersOdooView
{
    [Column("MemberId")] [JsonPropertyName("Memberid")] public int MemberId { get; set; }
    [Column("Surname")] [JsonPropertyName("Surname")] public string? Surname { get; set; }
    [Column("Firstname")] [JsonPropertyName("Firstname")] public string? FirstName { get; set; }
    [Column("OtherName")] [JsonPropertyName("OtherName")] public string? OtherName { get; set; }
    [Column("gender")] [JsonPropertyName("gender")] public string? Gender { get; set; }
    [Column("address")] [JsonPropertyName("address")] public string? Address { get; set; }
    [Column("Email")] [JsonPropertyName("Email")] public string? Email { get; set; }
    [Column("Mobile")] [JsonPropertyName("Mobile")] public string? Mobile { get; set; }
    [Column("Category")] [JsonPropertyName("Category")] public string? Category { get; set; }
    [Column("Status")] [JsonPropertyName("Status")] public string? Status { get; set; }
    [Column("dob")] [JsonPropertyName("dob")] public DateTime? Dob { get; set; }
    [Column("title")] [JsonPropertyName("title")] public string? Title { get; set; }
    [Column("bankName")] [JsonPropertyName("bankName")] public string? BankName { get; set; }
    [Column("RegDate")] [JsonPropertyName("RegDate")] public DateTime? RegDate { get; set; }
    [Column("YearElected")] [JsonPropertyName("YearElected")] public DateTime? YearElected { get; set; }
    [Column("Paymentstatus")] [JsonPropertyName("Paymentstatus")] public string? PaymentStatus { get; set; }
    [Column("Dcountry")] [JsonPropertyName("Dcountry")] public string? DCountry { get; set; }
    [Column("State")] [JsonPropertyName("State")] public string? State { get; set; }

    [Column("AnnualSub"), Precision(18, 2)] [JsonPropertyName("AnnualSub")] public decimal? AnnualSub { get; set; }
    [Column("Arrears"), Precision(18, 2)] [JsonPropertyName("Arrears")] public decimal? Arrears { get; set; }
    [Column("BillingDate")] [JsonPropertyName("BillingDate")] public DateTime? BillingDate { get; set; }

    // Not columns of the view. They let this endpoint carry the same memberId and stateId as /api/members.
    [NotMapped] [JsonPropertyName("memberId")] public int MemberIdAlias => MemberId;
    [NotMapped] [JsonPropertyName("stateId")] public string? StateId { get; set; }
}
