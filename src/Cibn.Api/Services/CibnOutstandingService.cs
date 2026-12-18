using Cibn.Api.Data;
using Cibn.Api.Dtos;
using Cibn.Api.Entities;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

public sealed class CibnOutstandingService(CibnDbContext db) : ICibnOutstandingService
{
    public async Task<Paged<Outstanding>> GetAllAsync(OutstandingSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        var query = db.Outstandings.AsNoTracking();

        if (!string.IsNullOrEmpty(searchDto.MemberId))
        {
            var memberId = QueryParsing.ParseId(searchDto.MemberId, "memberId");
            query = query.Where(outstanding => outstanding.MemberId == memberId);
        }

        if (!string.IsNullOrEmpty(searchDto.PaymentOption))
        {
            query = query.Where(outstanding => outstanding.PaymentOption == searchDto.PaymentOption);
        }

        if (!string.IsNullOrEmpty(searchDto.TransactionId))
        {
            query = query.Where(outstanding => outstanding.TransactionId == searchDto.TransactionId);
        }

        var rows = await query
            .OrderByDirection(outstanding => outstanding.DatePaid, searchDto.Sort)
            .ThenByDirection(outstanding => outstanding.MemberId, searchDto.Sort)
            .Skip(QueryParsing.Offset(searchDto.Page, searchDto.Limit))
            .Take(searchDto.Limit)
            .ToListAsync(cancellationToken);
        var total = await query.TotalAsync(searchDto.Page, searchDto.Limit, rows.Count, cancellationToken);

        return new Paged<Outstanding>(rows, total, searchDto.Page, searchDto.Limit);
    }

    public Task<Outstanding?> GetByMemberIdAsync(int memberId, CancellationToken cancellationToken = default) =>
        db.Outstandings.AsNoTracking().FirstOrDefaultAsync(outstanding => outstanding.MemberId == memberId, cancellationToken);

    public Task<List<Outstanding>> GetPaidOutstandingAsync(CancellationToken cancellationToken = default) =>
        db.Outstandings.AsNoTracking().Where(outstanding => outstanding.Status == "1").ToListAsync(cancellationToken);
}
