using Cibn.Api.Data;
using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Exceptions;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

public sealed class CibnMemberService(CibnDbContext db) : ICibnMemberService
{
    public async Task<Paged<MemberResponseDto>> GetAllMembersAsync(MemberSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        var query = db.Members.AsNoTracking();

        // searchTerm is accepted by the API but does not narrow the result; use /search for that.
        if (!string.IsNullOrEmpty(searchDto.Category)) query = query.Where(member => member.Category == searchDto.Category);
        if (!string.IsNullOrEmpty(searchDto.Status)) query = query.Where(member => member.Status == searchDto.Status);
        if (!string.IsNullOrEmpty(searchDto.State)) query = query.Where(member => member.StateId == searchDto.State);
        if (!string.IsNullOrEmpty(searchDto.Branch)) query = query.Where(member => member.CibnBranch == searchDto.Branch);

        var rows = await Project(query.OrderByDirection(member => member.MemberId, searchDto.Sort))
            .Skip(QueryParsing.Offset(searchDto.Page, searchDto.Limit))
            .Take(searchDto.Limit)
            .ToListAsync(cancellationToken);
        var total = await query.TotalAsync(searchDto.Page, searchDto.Limit, rows.Count, cancellationToken);

        return new Paged<MemberResponseDto>(await ToResponseDtosAsync(rows, cancellationToken), total, searchDto.Page, searchDto.Limit);
    }

    public async Task<MemberDetailedResponseDto> GetMemberByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        var row = await Project(db.Members.AsNoTracking().Where(member => member.MemberId == id))
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            throw new HttpException("Member not found", 404);
        }

        var dto = ToDetailedResponseDto(row);
        dto.State = (await StateNamesAsync([row.MemberId], cancellationToken)).GetValueOrDefault(row.MemberId);
        return dto;
    }

    public async Task<Paged<MemberResponseDto>> SearchMembersAsync(string term, int page, int limit, SortOrder sort = SortOrder.Desc, CancellationToken cancellationToken = default)
    {
        var pattern = QueryParsing.Contains(term);
        var matches = db.Members
            .AsNoTracking()
            .Where(member => EF.Functions.Like(member.Email, pattern)
                             || EF.Functions.Like(member.Surname!, pattern)
                             || EF.Functions.Like(member.FirstName!, pattern)
                             || EF.Functions.Like(member.OtherName!, pattern)
                             || EF.Functions.Like(member.Mobile!, pattern));

        var rows = await Project(matches.OrderByDirection(member => member.MemberId, sort))
            .Skip(QueryParsing.Offset(page, limit))
            .Take(limit)
            .ToListAsync(cancellationToken);
        var total = await matches.TotalAsync(page, limit, rows.Count, cancellationToken);

        return new Paged<MemberResponseDto>(await ToResponseDtosAsync(rows, cancellationToken), total, page, limit);
    }

    /// <summary>
    /// Members holds only the state code. The state name comes from the Odoo view, for the members on this page; a
    /// member the view does not list gets <c>null</c>.
    /// </summary>
    private async Task<Dictionary<long, string?>> StateNamesAsync(IEnumerable<long> memberIds, CancellationToken cancellationToken)
    {
        var wanted = memberIds.Distinct().ToList();
        var names = new Dictionary<long, string?>();
        if (wanted.Count == 0)
        {
            return names;
        }

        var rows = await db.MembersOdooView
            .AsNoTracking()
            .Where(view => wanted.Contains(view.MemberId))
            .Select(view => new { view.MemberId, view.State })
            .ToListAsync(cancellationToken);

        foreach (var row in rows)
        {
            names.TryAdd(row.MemberId, row.State);
        }

        return names;
    }

    private async Task<List<MemberResponseDto>> ToResponseDtosAsync(List<MemberRow> rows, CancellationToken cancellationToken)
    {
        var names = await StateNamesAsync(rows.Select(row => row.MemberId), cancellationToken);
        return rows.Select(row =>
        {
            var dto = ToResponseDto(row);
            dto.State = names.GetValueOrDefault(row.MemberId);
            return dto;
        }).ToList();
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
        public string? InstitutionStatus { get; set; }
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
