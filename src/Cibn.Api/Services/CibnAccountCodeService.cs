using Cibn.Api.Data;
using Cibn.Api.Dtos;
using Cibn.Api.Entities;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

public sealed class CibnAccountCodeService(CibnDbContext db) : ICibnAccountCodeService
{
    public Task<List<AccountCode>> GetAllAsync(AccountCodeSearchDto searchDto, CancellationToken cancellationToken = default) =>
        db.AccountCodes
            .AsNoTracking()
            .OrderByDescending(code => code.DueCode)
            .Skip(QueryParsing.Offset(searchDto.Page, searchDto.Limit))
            .Take(searchDto.Limit)
            .ToListAsync(cancellationToken);
}
