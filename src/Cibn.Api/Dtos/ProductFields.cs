namespace Cibn.Api.Dtos;

/// <summary>One payable product and the view column that carries its amount.</summary>
public sealed record ProductField(int Id, string Key, string Description);

/// <summary>
/// All products and their corresponding keys. Used to map product amounts from <c>vw_membersODO</c> onto the
/// <c>products</c> list when fetching outstandings for a member.
/// <para>
/// This list comes from the <c>PaymentCategory</c> table. Update it whenever a product is added to or removed from
/// that table, or when a product's description changes.
/// </para>
/// <para>The order (including the out-of-sequence ids 16 and 39) is preserved from the original on purpose.</para>
/// </summary>
public static class ProductFields
{
    public static readonly IReadOnlyList<ProductField> All =
    [
        new(1, "ApplicationForm", "Application Form"),
        new(2, "RegistrationFee", "Registration Fee"),
        new(3, "DevelopmentLevy", "Development Levy"),
        new(4, "AnnualSub", "Annual Subscription"),
        new(5, "LateEntryFee", "Late Entry Fee"),
        new(6, "ExaminationRegistrationFee", "Examination Registration Fee"),
        new(7, "ExemptionFormFee", "Exemption Form Fee"),
        new(8, "TranscriptFeeLocal", "Transcript Fee (Local)"),
        new(9, "TranscriptFeeInternational", "Transcript Fee (International)"),
        new(10, "Syllabus", "Syllabus"),
        new(11, "LifeMembership", "Life Membership (optional)"),
        new(16, "LateExaminationRegistrationFee", "Late Examination Registration Fee"),
        new(13, "ResultChecking", "Result Checking"),
        new(14, "StatementOfResult", "Statement of Result"),
        new(15, "Arrears", "Arrears"),
        new(17, "Reactivation", "Reactivation"),
        new(18, "OtherPayments", "Other Payments"),
        new(19, "ACIBGraduatesInduction", "ACIB Graduates Induction"),
        new(20, "FellowshipInvestiture", "Fellowship Investiture"),
        new(21, "MembershipDirectoryDownload", "Membership Directory Download"),
        new(22, "DocumentDownload", "Document Download"),
        new(23, "FellowshipPlague", "Fellowship Plaque"),
        new(24, "RevisionClasses", "Revision Classes"),
        new(25, "PracticeLicense", "Practice License"),
        new(39, "TieScarf", "Tie/Scarf"),
        new(27, "ExemptionFee", "Exemption Fee"),
        new(28, "ExaminationFeeCIB", "Examination Fee-CIB"),
        new(29, "ExaminationFeeProfessional", "Examination Fee-Professional"),
        new(30, "ExaminationFeeMicrofinance", "Examination Fee-Microfinance"),
        new(31, "InductionStole", "Induction Stole"),
        new(32, "GuestFee", "Guest Fee"),
        new(34, "MCIBGraduatesInduction", "MCIB Graduates Induction"),
        new(35, "CIBGraduatesInduction", "CIB Graduates Induction"),
        new(36, "ExaminerReportFee", "Examiner Report Fee"),
        new(37, "CertificateProgrammeExaminationRegistrationFee", "Certificate Programme Examination Registration Fee"),
        new(38, "MicroFinanceManual", "Micro-Finance Manual"),
        new(40, "Medallion", "Medallion"),
        new(41, "SashStole", "Sash/Stole"),
        new(42, "SpecialCCPD", "Special CCPD"),
        new(43, "InvestitureFees", "Investiture Fees"),
        new(44, "RefundOnInduction", "Refund on Induction"),
        new(46, "ConversionOfRefundOnInductionToCreditSurplus", "Conversion of refund on Induction to Credit Surplus"),
        new(47, "InductionRefundUtilizedForExamRegistration", "Induction refund utilized for Exam registration"),
        new(48, "ConversionOfRefundOnExemptionToCreditSurplus", "Conversion of refund on Exemption to Credit Surplus"),
        new(49, "InductionFee", "Induction Fee"),
        new(50, "CCPD", "CCPD"),
        new(51, "StudentAffairs", "Student Affairs"),
        new(52, "InductionFeeUnpaid", "Induction Fee-Unpaid"),
        new(53, "AnnualBankingAndFinanceConference", "Annual Banking and Finance Conference"),
    ];
}
