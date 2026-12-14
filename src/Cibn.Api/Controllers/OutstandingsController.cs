using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;
using Cibn.Api.Exceptions;
using Cibn.Api.Security;
using Cibn.Api.Services;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cibn.Api.Controllers;

/// <summary>Outstanding records management endpoints.</summary>
[ApiController]
[Route("api/outstandings")]
[Authorize(Policy = ReadAccess.Policy)]
public class OutstandingsController(ICibnOutstandingService outstandings) : ControllerBase
{
    /// <summary>Get all outstanding records.</summary>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page</param>
    /// <param name="memberId">Filter by member ID</param>
    /// <param name="paymentOption">Filter by payment option</param>
    /// <param name="transactionId">Filter by transaction ID</param>
    [HttpGet]
    [ProducesResponseType<List<Outstanding>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? page,
        [FromQuery] int? limit,
        [FromQuery] string? memberId,
        [FromQuery] string? paymentOption,
        [FromQuery] string? transactionId,
        CancellationToken cancellationToken)
    {
        var searchDto = new OutstandingSearchDto
        {
            Page = QueryParsing.PageOrDefault(page),
            Limit = QueryParsing.LimitOrDefault(limit),
            MemberId = memberId,
            PaymentOption = paymentOption,
            TransactionId = transactionId,
        };

        var result = await outstandings.GetAllAsync(searchDto, cancellationToken);
        if (result.Count == 0)
        {
            throw new HttpException(
                CriteriaMessage.NotFound(
                    "Outstandings",
                    searchDto.Page,
                    searchDto.Limit,
                    ("memberId", searchDto.MemberId),
                    ("paymentOption", searchDto.PaymentOption),
                    ("transactionId", searchDto.TransactionId)),
                404);
        }

        return Ok(result);
    }

    /// <summary>Get outstanding records by member ID.</summary>
    /// <param name="memberId">Member ID</param>
    [HttpGet("member/{memberId}")]
    [ProducesResponseType<Outstanding>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByMemberId(string memberId, CancellationToken cancellationToken)
    {
        var outstanding = await outstandings.GetByMemberIdAsync(QueryParsing.ParseId(memberId, "member id"), cancellationToken);
        return outstanding is null
            ? throw new HttpException($"Outstanding not found for member ID: {memberId}", 404)
            : Ok(outstanding);
    }
}
