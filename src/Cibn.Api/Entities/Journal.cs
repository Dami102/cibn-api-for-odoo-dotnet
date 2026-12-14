using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cibn.Api.Entities;

/// <summary>
/// Maps the <c>Journal</c> table of the journal database. All value columns are declared as strings, exactly
/// as they were in the TypeORM entity.
/// </summary>
[Table("Journal")]
public class Journal
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    [Column("Journal_Seqno")]
    public string JournalSeqno { get; set; } = string.Empty;

    [Column("Journal_ID")] public string? JournalId { get; set; }
    [Column("D_C")] public string Dc { get; set; } = string.Empty;
    [Column("Pay_Method")] public string? PayMethod { get; set; }
    [Column("Account_Code")] public string? AccountCode { get; set; }
    [Column("Journal_Desc")] public string? JournalDesc { get; set; }
    [Column("Post_Flag")] public string? PostFlag { get; set; }
    [Column("Amount_Paid")] public string? AmountPaid { get; set; }
    [Column("Journal_Date")] public string? JournalDate { get; set; }
    [Column("Check_Date")] public string? CheckDate { get; set; }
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
