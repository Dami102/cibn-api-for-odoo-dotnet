using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cibn.Api.Entities;

/// <summary>
/// Maps the <c>Journal</c> table of the journal database. Property types follow the real column types
/// (<c>int</c>, <c>float</c>, <c>datetime</c>); EF Core cannot read those columns into strings.
/// </summary>
[Table("Journal")]
public class Journal
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    [Column("Journal_Seqno")]
    public int JournalSeqno { get; set; }

    [Column("Journal_ID")] public string? JournalId { get; set; }
    [Column("D_C")] public string? Dc { get; set; }
    [Column("Pay_Method")] public string? PayMethod { get; set; }
    [Column("Account_Code")] public string? AccountCode { get; set; }
    [Column("Journal_Desc")] public string? JournalDesc { get; set; }
    [Column("Post_Flag")] public string? PostFlag { get; set; }
    [Column("Amount_Paid")] public decimal? AmountPaid { get; set; }
    [Column("Journal_Date", TypeName = "datetime")] public DateTime? JournalDate { get; set; }
    [Column("Check_Date", TypeName = "datetime")] public DateTime? CheckDate { get; set; }
    [Column("Bank_Code")] public string? BankCode { get; set; }
    [Column("Member_No")] public string? MemberNo { get; set; }
    [Column("Bank_ID")] public string? BankId { get; set; }
    [Column("Bank_Branch")] public string? BankBranch { get; set; }
    [Column("Cheque_Type")] public string? ChequeType { get; set; }
    [Column("Receipt_No")] public string? ReceiptNo { get; set; }
    [Column("PMT_Ref")] public string? PmtRef { get; set; }
    [Column("PMT_Loc")] public string? PmtLoc { get; set; }
    [Column("PMT_Cat")] public string? PmtCat { get; set; }
    [Column("Income_Code")] public string? IncomeCode { get; set; }
    [Column("Username")] public string? Username { get; set; }
    [Column("DepositBank")] public string? DepositBank { get; set; }
    [Column("PayStackRef")] public string? PayStackRef { get; set; }
}
