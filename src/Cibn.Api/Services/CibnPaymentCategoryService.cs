using Cibn.Api.Data;
using Cibn.Api.Entities;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

public sealed class CibnPaymentCategoryService(CibnDbContext db) : ICibnPaymentCategoryService
{
    /// <summary>
    /// One page of categories when <paramref name="page"/> or <paramref name="limit"/> is given; otherwise every
    /// category, sent as a single page whose limit is the number of categories.
    /// </summary>
    public async Task<Paged<PaymentCategory>> GetAllAsync(
        int? page,
        int? limit,
        SortOrder sort = SortOrder.Desc,
        CancellationToken cancellationToken = default)
    {
        var ordered = db.PaymentCategories.AsNoTracking().OrderByDirection(category => category.Id, sort);

        if (page is null && limit is null)
        {
            var all = await ordered.ToListAsync(cancellationToken);
            return new Paged<PaymentCategory>(all, all.Count, 1, all.Count);
        }

        var pageNumber = QueryParsing.PageOrDefault(page);
        var pageSize = QueryParsing.LimitOrDefault(limit);
        var rows = await ordered
            .Skip(QueryParsing.Offset(pageNumber, pageSize))
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        var total = await db.PaymentCategories.TotalAsync(pageNumber, pageSize, rows.Count, cancellationToken);

        return new Paged<PaymentCategory>(rows, total, pageNumber, pageSize);
    }
}
