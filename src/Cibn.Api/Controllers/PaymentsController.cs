using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Infrastructure;
using Cibn.Api.Security;
using Cibn.Api.Services;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cibn.Api.Controllers;

/// <summary>Payment endpoints.</summary>
[ApiController]
[Route("api/payments")]
[Authorize(Policy = ReadAccess.Policy)]
public class PaymentsController(ICibnPaymentService payments) : ControllerBase
{
    /// <summary>Get all payments, newest first.</summary>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page (default 10, maximum 500)</param>
    /// <param name="sort">Sort direction: asc or desc (default desc)</param>
    /// <param name="memberNo">Filter by member number</param>
    /// <param name="paymentId">Filter by payment ID</param>
    /// <param name="cYear">Filter by year</param>
    /// <param name="paymentOption">Filter by payment option</param>
    /// <param name="transactionId">Filter by transaction ID</param>
    /// <param name="payStackRef">Filter by PayStack reference</param>
    /// <param name="startDate">Filter by start date. Without it no date filter is applied.</param>
    /// <param name="endDate">Filter by end date. Defaults to now when a start date is given.</param>
    [HttpGet]
    [ProducesResponseType<PagedResponse<PaymentResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? page,
        [FromQuery] int? limit,
        [FromQuery] string? memberNo,
        [FromQuery] string? paymentId,
        [FromQuery] string? cYear,
        [FromQuery] string? paymentOption,
        [FromQuery] string? transactionId,
        [FromQuery] string? payStackRef,
        [FromQuery] string? startDate,
        [FromQuery] string? endDate,
        [FromQuery] string? sort,
        CancellationToken cancellationToken)
    {
        var searchDto = new PaymentSearchDto
        {
            Page = QueryParsing.PageOrDefault(page),
            Limit = QueryParsing.LimitOrDefault(limit),
            Sort = Sorting.ParseSort(sort),
            MemberNo = memberNo,
            PaymentId = paymentId,
            CYear = cYear,
            PaymentOption = paymentOption,
            TransactionId = transactionId,
            PayStackRef = payStackRef,
            StartDate = startDate ?? string.Empty,
            EndDate = string.IsNullOrEmpty(endDate) ? IsoDates.NowIso() : endDate,
        };

        return this.OkPage(await payments.GetAllPaymentsAsync(searchDto, cancellationToken));
    }

    /// <summary>Search payments.</summary>
    /// <param name="term">Search term (memberNo, paymentId, transactionId, payStackRef, paymentOption)</param>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page (default 100, maximum 500)</param>
    /// <param name="sort">Sort direction: asc or desc (default desc)</param>
    [HttpGet("search")]
    [ProducesResponseType<PagedResponse<PaymentResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Search(
        [FromQuery] string? term,
        [FromQuery] int? page,
        [FromQuery] int? limit,
        [FromQuery] string? sort,
        CancellationToken cancellationToken) =>
        this.OkPage(await payments.SearchPaymentsAsync(
            QueryParsing.RequireTerm(term),
            QueryParsing.PageOrDefault(page),
            QueryParsing.LimitOrDefault(limit, QueryParsing.DefaultSearchLimit),
            Sorting.ParseSort(sort),
            cancellationToken));

    /// <summary>Get payment by transaction ID.</summary>
    /// <param name="transactionId">Transaction ID</param>
    [HttpGet("{transactionId}")]
    [ProducesResponseType<PaymentResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByTransactionId(string transactionId, CancellationToken cancellationToken) =>
        Ok(await payments.GetPaymentByTransactionIdAsync(transactionId, cancellationToken));
}
