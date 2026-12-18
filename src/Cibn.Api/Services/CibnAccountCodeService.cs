using Cibn.Api.Data;
using Cibn.Api.Dtos;
using Cibn.Api.Entities;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

public sealed class CibnAccountCodeService(CibnDbContext db) : ICibnAccountCodeService
{
    public async Task<Paged<AccountCode>> GetAllAsync(AccountCodeSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        var rows = await db.AccountCodes
            .AsNoTracking()
            // DueCode is stored as text, so sort by length first to get numeric order (5210001 before 60587).
            .OrderByDirection(code => code.DueCode.ToString().Length, searchDto.Sort)
            .ThenByDirection(code => code.DueCode, searchDto.Sort)
            .Skip(QueryParsing.Offset(searchDto.Page, searchDto.Limit))
            .Take(searchDto.Limit)
            .ToListAsync(cancellationToken);
        var total = await db.AccountCodes.TotalAsync(searchDto.Page, searchDto.Limit, rows.Count, cancellationToken);

        return new Paged<AccountCode>(rows, total, searchDto.Page, searchDto.Limit);
    }
}
