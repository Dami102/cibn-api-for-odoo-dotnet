using Cibn.Api.Data;
using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Exceptions;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

public sealed class CibnMemberService(CibnDbContext db) : ICibnMemberService
{
    public async Task<List<MemberResponseDto>> GetAllMembersAsync(MemberSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        var query = db.Members.AsNoTracking();

        // Only the category filter is applied; status/state/branch/searchTerm are accepted by the API but, as in the
        // original implementation, do not narrow the result.
        if (!string.IsNullOrEmpty(searchDto.Category))
        {
            query = query.Where(member => member.Category == searchDto.Category);
        }

        var rows = await Project(query.OrderBy(member => member.MemberId))
            .Skip(QueryParsing.Offset(searchDto.Page, searchDto.Limit))
            .Take(searchDto.Limit)
            .ToListAsync(cancellationToken);

        return rows.Select(ToResponseDto).ToList();
    }

    public async Task<MemberDetailedResponseDto> GetMemberByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        var row = await Project(db.Members.AsNoTracking().Where(member => member.MemberId == id))
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? throw new HttpException("Member not found", 404) : ToDetailedResponseDto(row);
    }

    public async Task<List<MemberResponseDto>> SearchMembersAsync(string? searchTerm, CancellationToken cancellationToken = default)
    {
        if (searchTerm is null)
        {
            return [];
        }

        var pattern = QueryParsing.Contains(searchTerm);
        var rows = await Project(db.Members
                .AsNoTracking()
                .Where(member => EF.Functions.Like(member.Email, pattern)
                                 || EF.Functions.Like(member.Surname!, pattern)
                                 || EF.Functions.Like(member.FirstName!, pattern)
                                 || EF.Functions.Like(member.OtherName!, pattern)
                                 || EF.Functions.Like(member.Mobile!, pattern))
                .OrderBy(member => member.MemberId))
            .ToListAsync(cancellationToken);

        return rows.Select(ToResponseDto).ToList();
    }

    /// <summary>Selects just the columns the API exposes, so password hashes and photos are never read.</summary>
    private static IQueryable<MemberRow> Project(IQueryable<Entities.Member> members) =>
        members.Select(member => new MemberRow
        {
            MemberId = member.MemberId,
            Title = member.Title,
            Surname = member.Surname,
            FirstName = member.FirstName,
            OtherName = member.OtherName,
            Email = member.Email,
            Mobile = member.Mobile,
            Category = member.Category,
            Status = member.Status,
            PaymentStatus = member.PaymentStatus,
            BankName = member.BankName,
            Country = member.Country,
            Gender = member.Gender,
            Address = member.Address,
            StateId = member.StateId,
            PresentPosition = member.PresentPosition,
            OfficePhone = member.OfficePhone,
            Telephone = member.Telephone,
            InstitutionStatus = member.InstitutionStatus,
            Dob = member.Dob,
            CibnBranch = member.CibnBranch,
            Zone = member.Zone,
            OfficeEmail = member.OfficeEmail,
            Nin = member.Nin,
            ExamStage = member.ExamStage,
            RegDate = member.RegDate,
            Department = member.Department,
            McibYear = member.McibYear,
            FcibYear = member.FcibYear,
            HcibYear = member.HcibYear,
        });

    private static MemberResponseDto ToResponseDto(MemberRow member) => Fill(new MemberResponseDto(), member);

    private static MemberDetailedResponseDto ToDetailedResponseDto(MemberRow member)
    {
        var dto = Fill(new MemberDetailedResponseDto(), member);
        dto.OfficeEmail = member.OfficeEmail;
        dto.Nin = member.Nin;
        dto.ExamStage = member.ExamStage;
        dto.RegDate = member.RegDate;
        dto.Department = member.Department;
        dto.McibYear = member.McibYear;
        dto.FcibYear = member.FcibYear;
        dto.HcibYear = member.HcibYear;
        return dto;
    }

    private static T Fill<T>(T dto, MemberRow member) where T : MemberResponseDto
    {
        dto.MemberId = member.MemberId;
        dto.Title = member.Title;
        dto.Email = member.Email;
        dto.FullName = FullName(member.Surname, member.FirstName, member.OtherName);
        dto.PhoneNumber = member.Mobile;
        dto.Category = member.Category;
        dto.Status = member.Status;
        dto.PaymentStatus = member.PaymentStatus;
        dto.BankName = member.BankName;
        dto.Country = member.Country;
        dto.Gender = member.Gender;
        dto.Address = member.Address;
        dto.StateId = member.StateId;
        dto.PresentPosition = member.PresentPosition;
        dto.OfficePhone = member.OfficePhone;
        dto.Telephone = member.Telephone;
        dto.InstitutionStatus = member.InstitutionStatus;
        dto.Dob = member.Dob;
        dto.Branch = member.CibnBranch;
        dto.Zone = member.Zone;
        return dto;
    }

    /// <summary>"Surname FirstName OtherName", skipping any part that is missing.</summary>
    public static string FullName(string? surname, string? firstName, string? otherName) =>
        string.Join(' ', new[] { surname, firstName, otherName }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part!.Trim()));

    private sealed class MemberRow
    {
        public long MemberId { get; set; }
        public string? Title { get; set; }
        public string? Surname { get; set; }
        public string? FirstName { get; set; }
        public string? OtherName { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? Mobile { get; set; }
        public string? Category { get; set; }
        public string? Status { get; set; }
        public string? PaymentStatus { get; set; }
        public string? BankName { get; set; }
        public string? Country { get; set; }
        public string? Gender { get; set; }
        public string? Address { get; set; }
        public string? StateId { get; set; }
        public string? PresentPosition { get; set; }
        public string? OfficePhone { get; set; }
        public string? Telephone { get; set; }
        public short? InstitutionStatus { get; set; }
        public DateTime? Dob { get; set; }
        public string? CibnBranch { get; set; }
        public string? Zone { get; set; }
        public string? OfficeEmail { get; set; }
        public string? Nin { get; set; }
        public string? ExamStage { get; set; }
        public DateTime? RegDate { get; set; }
        public string? Department { get; set; }
        public DateTime? McibYear { get; set; }
        public DateTime? FcibYear { get; set; }
        public DateTime? HcibYear { get; set; }
    }
}
