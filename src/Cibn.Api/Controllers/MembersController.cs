using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Exceptions;
using Cibn.Api.Security;
using Cibn.Api.Services;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cibn.Api.Controllers;

/// <summary>Member endpoints.</summary>
[ApiController]
[Route("api/members")]
[Authorize(Policy = ReadAccess.Policy)]
public class MembersController(ICibnMemberService members) : ControllerBase
{
    /// <summary>Get all members, ordered by member ID.</summary>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page (default 10, maximum 500)</param>
    /// <param name="sort">Sort direction: asc or desc (default desc)</param>
    /// <param name="category">Filter by category</param>
    /// <param name="status">Filter by status</param>
    /// <param name="state">Filter by state code</param>
    /// <param name="branch">Filter by branch</param>
    /// <param name="searchTerm">Accepted for compatibility; does not filter. Use /search.</param>
    [HttpGet]
    [ProducesResponseType<PagedResponse<MemberResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? page,
        [FromQuery] int? limit,
        [FromQuery] string? category,
        [FromQuery] string? status,
        [FromQuery] string? state,
        [FromQuery] string? branch,
        [FromQuery] string? searchTerm,
        [FromQuery] string? sort,
        CancellationToken cancellationToken)
    {
        var searchDto = new MemberSearchDto
        {
            Page = QueryParsing.PageOrDefault(page),
            Limit = QueryParsing.LimitOrDefault(limit),
            Sort = Sorting.ParseSort(sort),
            Category = category,
            Status = status,
            State = state,
            Branch = branch,
            SearchTerm = searchTerm,
        };

        return this.OkPage(await members.GetAllMembersAsync(searchDto, cancellationToken));
    }

    /// <summary>Search members.</summary>
    /// <param name="term">Search term (email, surname, first name, other name or mobile)</param>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page (default 100, maximum 500)</param>
    /// <param name="sort">Sort direction: asc or desc (default desc)</param>
    [HttpGet("search")]
    [ProducesResponseType<PagedResponse<MemberResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Search(
        [FromQuery] string? term,
        [FromQuery] int? page,
        [FromQuery] int? limit,
        [FromQuery] string? sort,
        CancellationToken cancellationToken) =>
        this.OkPage(await members.SearchMembersAsync(
            QueryParsing.RequireTerm(term),
            QueryParsing.PageOrDefault(page),
            QueryParsing.LimitOrDefault(limit, QueryParsing.DefaultSearchLimit),
            Sorting.ParseSort(sort),
            cancellationToken));

    /// <summary>Get member by ID.</summary>
    /// <param name="id">Member ID</param>
    [HttpGet("{id}")]
    [ProducesResponseType<MemberDetailedResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken cancellationToken) =>
        Ok(await members.GetMemberByIdAsync(QueryParsing.ParseLong(id, "member id"), cancellationToken));
}
