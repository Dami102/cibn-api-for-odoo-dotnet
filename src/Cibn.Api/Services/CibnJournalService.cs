using Cibn.Api.Data;
using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;
using Cibn.Api.Exceptions;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

public sealed class CibnJournalService(JournalDbContext db) : ICibnJournalService
{
    public async Task<List<JournalResponseDto>> GetAllJournalsAsync(JournalSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        var query = db.Journals.AsNoTracking();

        // searchTerm / startDate / endDate are accepted by the API but, as in the original, are not applied here.
        if (!string.IsNullOrEmpty(searchDto.JournalId)) query = query.Where(j => j.JournalId == searchDto.JournalId);
        if (!string.IsNullOrEmpty(searchDto.MemberNo)) query = query.Where(j => j.MemberNo == searchDto.MemberNo);
        if (!string.IsNullOrEmpty(searchDto.Dc)) query = query.Where(j => j.Dc == searchDto.Dc);
        if (!string.IsNullOrEmpty(searchDto.PayMethod)) query = query.Where(j => j.PayMethod == searchDto.PayMethod);
        if (!string.IsNullOrEmpty(searchDto.PostFlag)) query = query.Where(j => j.PostFlag == searchDto.PostFlag);

        var journals = await query
            .OrderBy(j => j.JournalSeqno)
            .Skip(QueryParsing.Offset(searchDto.Page, searchDto.Limit))
            .Take(searchDto.Limit)
            .ToListAsync(cancellationToken);

        return journals.Select(ToResponseDto).ToList();
    }

    public async Task<JournalDetailedResponseDto> GetJournalBySeqnoAsync(string seqno, CancellationToken cancellationToken = default)
    {
        var journal = await db.Journals
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.JournalSeqno == seqno, cancellationToken);

        return journal is null ? throw new HttpException("Journal not found", 404) : ToDetailedResponseDto(journal);
    }

    public async Task<List<JournalResponseDto>> SearchJournalsAsync(string? searchTerm, CancellationToken cancellationToken = default)
    {
        if (searchTerm is null)
        {
            return [];
        }

        var pattern = QueryParsing.Contains(searchTerm);
        var journals = await db.Journals
            .AsNoTracking()
            .Where(j => EF.Functions.Like(j.JournalId!, pattern)
                        || EF.Functions.Like(j.MemberNo!, pattern)
                        || EF.Functions.Like(j.JournalDesc!, pattern)
                        || EF.Functions.Like(j.ReceiptNo!, pattern)
                        || EF.Functions.Like(j.PmtRef!, pattern))
            .OrderBy(j => j.JournalSeqno)
            .ToListAsync(cancellationToken);

        return journals.Select(ToResponseDto).ToList();
    }

    private static JournalResponseDto ToResponseDto(Journal journal) => Fill(new JournalResponseDto(), journal);

    private static JournalDetailedResponseDto ToDetailedResponseDto(Journal journal)
    {
        var dto = Fill(new JournalDetailedResponseDto(), journal);
        dto.CheckDate = journal.CheckDate;
        dto.BankCode = journal.BankCode;
        dto.BankId = journal.BankId;
        dto.BankBranch = journal.BankBranch;
        dto.ChequeType = journal.ChequeType;
        dto.PmtLoc = journal.PmtLoc;
        dto.PmtCat = journal.PmtCat;
        dto.IncomeCode = journal.IncomeCode;
        dto.DepositBank = journal.DepositBank;
        dto.PayStackRef = journal.PayStackRef;
        return dto;
    }

    private static T Fill<T>(T dto, Journal journal) where T : BaseJournalDto
    {
        dto.JournalSeqno = journal.JournalSeqno;
        dto.JournalId = journal.JournalId;
        dto.Dc = journal.Dc;
        dto.PayMethod = journal.PayMethod;
        dto.AccountCode = journal.AccountCode;
        dto.JournalDesc = journal.JournalDesc;
        dto.PostFlag = journal.PostFlag;
        dto.AmountPaid = journal.AmountPaid;
        dto.JournalDate = journal.JournalDate;
        dto.MemberNo = journal.MemberNo;
        dto.ReceiptNo = journal.ReceiptNo;
        dto.PmtRef = journal.PmtRef;
        dto.Username = journal.Username;
        return dto;
    }
}
