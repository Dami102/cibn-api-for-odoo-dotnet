using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Cibn.Api.Entities;

/// <remarks>
/// Returned to API clients as-is. Most JSON names are the camelCase of the C# name; <c>DevLevy</c> and
/// <c>Induction</c> are PascalCase in the original API and are pinned here.
/// </remarks>
[Table("outstanding")]
public class Outstanding
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    [Column("MemberId")]
    public int MemberId { get; set; }

    [Column("OldNumber", TypeName = "nvarchar(255)")] public string? OldNumber { get; set; }

    [Column("Debt")] public decimal? Debt { get; set; }

    [Column("DevLevy")]
    [JsonPropertyName("DevLevy")]
    public decimal? DevLevy { get; set; }

    [Column("AmountPaid")] public decimal? AmountPaid { get; set; }

    [Column("Status", TypeName = "nvarchar(255)")] public string? Status { get; set; }
    [Column("PaymentOption", TypeName = "nvarchar(255)")] public string? PaymentOption { get; set; }
    [Column("DatePaid", TypeName = "datetime")] public DateTime? DatePaid { get; set; }

    [Column("TransactionID", TypeName = "nvarchar(255)")] public string? TransactionId { get; set; }

    [Column("OldDebt")] public decimal? OldDebt { get; set; }
    [Column("OldLevy")] public decimal? OldDevLevy { get; set; }
    [Column("CreditSurplus")] public decimal? CreditSurplus { get; set; }

    [Column("EnabledBy", TypeName = "nvarchar(255)")] public string? EnabledBy { get; set; }

    [Column("Arrears")] public decimal? Arrears { get; set; }
    [Column("AnnualSub")] public decimal? AnnualSub { get; set; }
    [Column("Investiture")] public decimal? Investiture { get; set; }
    [Column("OldArrears")] public decimal? OldArrears { get; set; }
    [Column("Oldarrears30042023")] public decimal? OldArrears30042023 { get; set; }

    [Column("Induction")]
    [JsonPropertyName("Induction")]
    public decimal? Induction { get; set; }
}
