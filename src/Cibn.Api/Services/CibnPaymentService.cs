using Cibn.Api.Data;
using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;
using Cibn.Api.Exceptions;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

public sealed class CibnPaymentService(CibnDbContext db) : ICibnPaymentService
{
    public async Task<Paged<PaymentResponseDto>> GetAllPaymentsAsync(PaymentSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        var query = db.PaymentDetails.AsNoTracking();

        if (!string.IsNullOrEmpty(searchDto.MemberNo)) query = query.Where(p => p.MemberNo == searchDto.MemberNo);
        if (!string.IsNullOrEmpty(searchDto.PaymentId)) query = query.Where(p => p.PaymentId == searchDto.PaymentId);
        if (!string.IsNullOrEmpty(searchDto.CYear)) query = query.Where(p => p.CYear == searchDto.CYear);
        if (!string.IsNullOrEmpty(searchDto.PaymentOption)) query = query.Where(p => p.PaymentOption == searchDto.PaymentOption);
        if (!string.IsNullOrEmpty(searchDto.TransactionId)) query = query.Where(p => p.TransactionId == searchDto.TransactionId);
        if (!string.IsNullOrEmpty(searchDto.PayStackRef)) query = query.Where(p => p.PayStackRef == searchDto.PayStackRef);

        // An empty start date means "no date filter". Otherwise the range is inclusive on both ends.
        if (searchDto.StartDate != string.Empty)
        {
            var start = QueryParsing.ParseUtcDate(searchDto.StartDate, "startDate");
            var end = QueryParsing.ParseUtcDate(searchDto.EndDate, "endDate");
            query = query.Where(p => p.DatePaid >= start && p.DatePaid <= end);
        }

        var payments = await query
            .OrderByDirection(p => p.DatePaid, searchDto.Sort)
            .ThenByDirection(p => p.Id, searchDto.Sort)
            .Skip(QueryParsing.Offset(searchDto.Page, searchDto.Limit))
            .Take(searchDto.Limit)
            .ToListAsync(cancellationToken);
        var total = await query.TotalAsync(searchDto.Page, searchDto.Limit, payments.Count, cancellationToken);

        return new Paged<PaymentResponseDto>(payments.Select(ToResponseDto).ToList(), total, searchDto.Page, searchDto.Limit);
    }

    public async Task<PaymentResponseDto> GetPaymentByTransactionIdAsync(string transactionId, CancellationToken cancellationToken = default)
    {
        var payment = await db.PaymentDetails
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.TransactionId == transactionId, cancellationToken);

        return payment is null ? throw new HttpException("Payment not found", 404) : ToResponseDto(payment);
    }

    public async Task<Paged<PaymentResponseDto>> SearchPaymentsAsync(string term, int page, int limit, SortOrder sort = SortOrder.Desc, CancellationToken cancellationToken = default)
    {
        var pattern = QueryParsing.Contains(term);
        var matches = db.PaymentDetails
            .AsNoTracking()
            .Where(p => EF.Functions.Like(p.MemberNo!, pattern)
                        || EF.Functions.Like(p.PaymentId!, pattern)
                        || EF.Functions.Like(p.TransactionId!, pattern)
                        || EF.Functions.Like(p.PayStackRef!, pattern)
                        || EF.Functions.Like(p.PaymentOption!, pattern));

        var payments = await matches
            .OrderByDirection(p => p.DatePaid, sort)
            .ThenByDirection(p => p.Id, sort)
            .Skip(QueryParsing.Offset(page, limit))
            .Take(limit)
            .ToListAsync(cancellationToken);
        var total = await matches.TotalAsync(page, limit, payments.Count, cancellationToken);

        return new Paged<PaymentResponseDto>(payments.Select(ToResponseDto).ToList(), total, page, limit);
    }

    private static PaymentResponseDto ToResponseDto(PaymentDetail payment) => new()
    {
        Id = payment.Id,
        MemberNo = payment.MemberNo,
        PaymentId = payment.PaymentId,
        Amount = payment.Amount,
        CYear = payment.CYear,
        PaymentOption = payment.PaymentOption,
        DatePaid = payment.DatePaid,
        TransactionId = payment.TransactionId,
        PayStackRef = payment.PayStackRef,
    };
}
