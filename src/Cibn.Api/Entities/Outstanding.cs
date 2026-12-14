using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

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

    [Column("OldNumber", TypeName = "varchar(255)")] public string? OldNumber { get; set; }

    [Column("Debt"), Precision(18, 2)] public decimal? Debt { get; set; }

    [Column("DevLevy"), Precision(18, 2)]
    [JsonPropertyName("DevLevy")]
    public decimal? DevLevy { get; set; }

    [Column("AmountPaid"), Precision(18, 2)] public decimal? AmountPaid { get; set; }

    [Column("Status", TypeName = "varchar(255)")] public string? Status { get; set; }
    [Column("PaymentOption", TypeName = "varchar(255)")] public string? PaymentOption { get; set; }
    [Column("DatePaid", TypeName = "datetime")] public DateTime? DatePaid { get; set; }

    [Column("TransactionID", TypeName = "varchar(255)")] public string TransactionId { get; set; } = string.Empty;

    [Column("OldDebt"), Precision(18, 2)] public decimal? OldDebt { get; set; }
    [Column("OldLevy"), Precision(18, 2)] public decimal? OldDevLevy { get; set; }
    [Column("CreditSurplus"), Precision(18, 2)] public decimal? CreditSurplus { get; set; }

    [Column("EnabledBy", TypeName = "varchar(255)")] public string? EnabledBy { get; set; }

    [Column("Arrears"), Precision(18, 2)] public decimal? Arrears { get; set; }
    [Column("AnnualSub"), Precision(18, 2)] public decimal? AnnualSub { get; set; }
    [Column("Investiture"), Precision(18, 2)] public decimal? Investiture { get; set; }
    [Column("OldArrears"), Precision(18, 2)] public decimal? OldArrears { get; set; }
    [Column("Oldarrears30042023"), Precision(18, 2)] public decimal? OldArrears30042023 { get; set; }

    [Column("Induction"), Precision(18, 2)]
    [JsonPropertyName("Induction")]
    public decimal? Induction { get; set; }
}
