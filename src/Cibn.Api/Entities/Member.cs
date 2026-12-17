using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cibn.Api.Entities;

/// <summary>Maps the legacy <c>Members</c> table. Column names are kept exactly as in the database.</summary>
[Table("Members")]
public class Member
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    [Column("MemberId")]
    public long MemberId { get; set; }

    [Column("Title")] public string? Title { get; set; }
    [Column("Surname")] public string? Surname { get; set; }
    [Column("FirstName")] public string? FirstName { get; set; }
    [Column("OtherName")] public string? OtherName { get; set; }

    [Column("Email")] public string Email { get; set; } = string.Empty;
    [Column("OfficeEmail")] public string? OfficeEmail { get; set; }
    [Column("Password")] public string Password { get; set; } = string.Empty;

    [Column("Gender")] public string? Gender { get; set; }
    [Column("Address")] public string? Address { get; set; }
    [Column("Mobile")] public string? Mobile { get; set; }
    /// <summary>Stored as <c>float</c> in the database; exposed as text (see <c>CibnDbContext</c>).</summary>
    [Column("Telephone")] public string? Telephone { get; set; }
    /// <summary>Stored as <c>float</c> in the database; exposed as text (see <c>CibnDbContext</c>).</summary>
    [Column("OfficePhone")] public string? OfficePhone { get; set; }
    [Column("Category")] public string? Category { get; set; }
    [Column("Status")] public string? Status { get; set; }

    [Column("DOB", TypeName = "datetime")] public DateTime? Dob { get; set; }
    [Column("NIN")] public string? Nin { get; set; }
    [Column("Image")] public string? Image { get; set; }
    [Column("ExamStage")] public string? ExamStage { get; set; }
    [Column("OldNumber")] public string? OldNumber { get; set; }
    [Column("Bankname")] public string? BankName { get; set; }
    [Column("OLDBankName")] public string? OldBankName { get; set; }

    [Column("RegDate", TypeName = "datetime")] public DateTime? RegDate { get; set; }
    [Column("RoomID", TypeName = "int")] public int? RoomId { get; set; }
    [Column("Time", TypeName = "datetime")] public DateTime? Time { get; set; }
    [Column("LastPost", TypeName = "datetime")] public DateTime? LastPost { get; set; }
    [Column("Active", TypeName = "int")] public int? Active { get; set; }

    [Column("SecretQuestion")] public string? SecretQuestion { get; set; }
    [Column("Answer")] public string? Answer { get; set; }
    [Column("PassportEnabled")] public string? PassportEnabled { get; set; }
    [Column("IsActive", TypeName = "int")] public int? IsActive { get; set; }
    [Column("PaymentStatus")] public string? PaymentStatus { get; set; }
    [Column("CIBNBranch")] public string? CibnBranch { get; set; }
    [Column("YearElected", TypeName = "datetime")] public DateTime? YearElected { get; set; }
    [Column("BankAddress")] public string? BankAddress { get; set; }

    [Column("FirstQual")] public string? FirstQual { get; set; }
    [Column("FirstDisc")] public string? FirstDisc { get; set; }
    [Column("FirstInst")] public string? FirstInst { get; set; }
    [Column("oldFirstInst")] public string? OldFirstInst { get; set; }
    [Column("FirstYear")] public string? FirstYear { get; set; }
    [Column("SecondQual")] public string? SecondQual { get; set; }
    [Column("SecondDisc")] public string? SecondDisc { get; set; }
    [Column("SecondInst")] public string? SecondInst { get; set; }
    [Column("SecondYear")] public string? SecondYear { get; set; }
    [Column("ThirdQual")] public string? ThirdQual { get; set; }
    [Column("ThirdDisc")] public string? ThirdDisc { get; set; }
    [Column("ThirdInst")] public string? ThirdInst { get; set; }
    [Column("ThirdYear")] public string? ThirdYear { get; set; }

    [Column("BankCode")] public string? BankCode { get; set; }
    [Column("MCP")] public string? Mcp { get; set; }
    [Column("MFStatus")] public string? MfStatus { get; set; }
    [Column("OldStdNum")] public string? OldStdNum { get; set; }
    [Column("ChatActive")] public string? ChatActive { get; set; }
    [Column("LastLogin")] public string? LastLogin { get; set; }
    [Column("Datemodified")] public string? DateModified { get; set; }
    [Column("ApplicantID")] public string? ApplicantId { get; set; }
    [Column("Country")] public string? Country { get; set; }
    [Column("PresentPosition")] public string? PresentPosition { get; set; }
    [Column("ExamRegStatus")] public string? ExamRegStatus { get; set; }
    [Column("StaffID")] public string? StaffId { get; set; }
    [Column("DateFilled")] public string? DateFilled { get; set; }
    [Column("Department")] public string? Department { get; set; }
    [Column("InstitutionStatus")] public string? InstitutionStatus { get; set; }
    [Column("CRMNo")] public string? CrmNo { get; set; }
    [Column("Zone")] public string? Zone { get; set; }

    [Column("MCIBYear", TypeName = "datetime")] public DateTime? McibYear { get; set; }
    [Column("FCIBYear", TypeName = "datetime")] public DateTime? FcibYear { get; set; }
    [Column("HCIBYear", TypeName = "datetime")] public DateTime? HcibYear { get; set; }

    [Column("StateID")] public string? StateId { get; set; }
    [Column("FromDormant")] public string? FromDormant { get; set; }
    [Column("oldSecondInst")] public string? OldSecondInst { get; set; }
    [Column("oldthirdInst")] public string? OldThirdInst { get; set; }
    [Column("CBTPassword")] public string? CbtPassword { get; set; }
    [Column("ExtendedCategory")] public string? ExtendedCategory { get; set; }
    [Column("Email2")] public string? Email2 { get; set; }
    [Column("MatricYear")] public string? MatricYear { get; set; }
    [Column("MatricNo")] public string? MatricNo { get; set; }
    [Column("GraduationYear")] public string? GraduationYear { get; set; }

    [Column("NKSurname")] public string? NkSurname { get; set; }
    [Column("NKOthername")] public string? NkOtherName { get; set; }
    [Column("NKEmail")] public string? NkEmail { get; set; }
    [Column("NKMobile")] public string? NkMobile { get; set; }

    /// <summary>Database default is <c>1</c>; new members are active unless stated otherwise.</summary>
    [Column("Accountactive", TypeName = "bit")] public bool AccountActive { get; set; } = true;

    public List<RefreshToken> RefreshTokens { get; set; } = [];
}
