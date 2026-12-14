using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;
using Cibn.Api.Exceptions;
using Cibn.Api.Infrastructure;
using Cibn.Api.Security;
using Cibn.Api.Services;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cibn.Api.Controllers;

/// <summary>Member Odoo view endpoints.</summary>
[ApiController]
[Route("api/memberodooview")]
[Authorize(Policy = ReadAccess.Policy)]
public class MemberOdooViewController(IMembersOdooViewService membersView) : ControllerBase
{
    /// <summary>Get all member Odoo view records.</summary>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page</param>
    /// <param name="memberId">Filter by member ID</param>
    [HttpGet]
    [ProducesResponseType<List<MembersOdooView>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? page,
        [FromQuery] int? limit,
        [FromQuery] string? memberId,
        CancellationToken cancellationToken)
    {
        var searchDto = new MemberOdooViewSearchDto
        {
            Page = QueryParsing.PageOrDefault(page),
            Limit = QueryParsing.LimitOrDefault(limit),
            MemberId = memberId,
        };

        var result = await membersView.GetAllAsync(searchDto, cancellationToken);
        if (result.Count == 0)
        {
            // Wording ("Outstandings") and the always-present endDate are carried over from the original messages.
            throw new HttpException(
                CriteriaMessage.NotFound(
                    "Outstandings",
                    searchDto.Page,
                    searchDto.Limit,
                    ("endDate", searchDto.EndDate),
                    ("memberId", searchDto.MemberId)),
                404);
        }

        return Ok(result);
    }

    /// <summary>Get Member Odoo view record by member ID.</summary>
    /// <param name="memberId">Member ID</param>
    [HttpGet("member/{memberId}")]
    [ProducesResponseType<MembersOdooView>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByMemberId(string memberId, CancellationToken cancellationToken)
    {
        var member = await membersView.GetByMemberIdAsync(QueryParsing.ParseId(memberId, "member id"), cancellationToken);
        return member is null
            ? throw new HttpException($"Outstanding not found for member ID: {memberId}", 404)
            : Ok(member);
    }

    /// <summary>Get members with outstanding amounts, with their amounts listed as products.</summary>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page</param>
    /// <param name="memberId">Filter by member ID</param>
    /// <param name="startDate">Filter by billing start date. Without it no date filter is applied.</param>
    /// <param name="endDate">Filter by billing end date. Defaults to now.</param>
    [HttpGet("outstandings")]
    [ProducesResponseType<List<VwOutstandingsDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOutstanding(
        [FromQuery] int? page,
        [FromQuery] int? limit,
        [FromQuery] string? memberId,
        [FromQuery] string? startDate,
        [FromQuery] string? endDate,
        CancellationToken cancellationToken)
    {
        var searchDto = new MemberOdooViewSearchDto
        {
            Page = QueryParsing.PageOrDefault(page),
            Limit = QueryParsing.LimitOrDefault(limit),
            MemberId = memberId,
            StartDate = startDate ?? string.Empty,
            EndDate = string.IsNullOrEmpty(endDate) ? IsoDates.NowIso() : endDate,
        };

        var result = await membersView.GetOutstandingAsync(searchDto, cancellationToken);
        if (result.Count == 0)
        {
            throw new HttpException(
                CriteriaMessage.NotFound(
                    "Outstandings",
                    searchDto.Page,
                    searchDto.Limit,
                    ("endDate", searchDto.EndDate),
                    ("memberId", searchDto.MemberId),
                    ("startDate", searchDto.StartDate)),
                404);
        }

        return Ok(result);
    }
}
