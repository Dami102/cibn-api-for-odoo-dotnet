using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Entities;

/// <summary>Composite primary key (<c>Id</c>, <c>TransactionID</c>), as in the TypeORM entity.</summary>
[Table("PaymentDetail")]
[PrimaryKey(nameof(Id), nameof(TransactionId))]
public class PaymentDetail
{
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    [Column("Id")]
    public int Id { get; set; }

    [Column("MemberNo", TypeName = "varchar(255)")] public string? MemberNo { get; set; }
    [Column("PaymentId", TypeName = "varchar(255)")] public string? PaymentId { get; set; }

    [Column("Amount"), Precision(18, 2)] public decimal? Amount { get; set; }

    [Column("CYear", TypeName = "varchar(255)")] public string? CYear { get; set; }
    [Column("PaymentOption", TypeName = "varchar(255)")] public string? PaymentOption { get; set; }
    [Column("DatePaid", TypeName = "datetime")] public DateTime? DatePaid { get; set; }

    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    [Column("TransactionID", TypeName = "varchar(255)")]
    public string TransactionId { get; set; } = string.Empty;

    [Column("PayStackRef", TypeName = "varchar(255)")] public string? PayStackRef { get; set; }
}
