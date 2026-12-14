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
    /// <summary>Get all members.</summary>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page</param>
    /// <param name="category">Filter by category</param>
    /// <param name="status">Accepted for compatibility; does not currently filter.</param>
    /// <param name="state">Accepted for compatibility; does not currently filter.</param>
    /// <param name="branch">Accepted for compatibility; does not currently filter.</param>
    /// <param name="searchTerm">Accepted for compatibility; does not currently filter.</param>
    [HttpGet]
    [ProducesResponseType<List<MemberResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? page,
        [FromQuery] int? limit,
        [FromQuery] string? category,
        [FromQuery] string? status,
        [FromQuery] string? state,
        [FromQuery] string? branch,
        [FromQuery] string? searchTerm,
        CancellationToken cancellationToken)
    {
        var searchDto = new MemberSearchDto
        {
            Page = QueryParsing.PageOrDefault(page),
            Limit = QueryParsing.LimitOrDefault(limit),
            Category = category,
            Status = status,
            State = state,
            Branch = branch,
            SearchTerm = searchTerm,
        };

        var result = await members.GetAllMembersAsync(searchDto, cancellationToken);
        return result.Count == 0 ? throw new HttpException("No members found", 404) : Ok(result);
    }

    /// <summary>Search members.</summary>
    /// <param name="term">Search term (email, surname, first name, other name or mobile)</param>
    [HttpGet("search")]
    [ProducesResponseType<List<MemberResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Search([FromQuery] string? term, CancellationToken cancellationToken)
    {
        var result = await members.SearchMembersAsync(term, cancellationToken);
        return result.Count == 0 ? throw new HttpException("No members found", 404) : Ok(result);
    }

    /// <summary>Get member by ID.</summary>
    /// <param name="id">Member ID</param>
    [HttpGet("{id}")]
    [ProducesResponseType<MemberDetailedResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken cancellationToken) =>
        Ok(await members.GetMemberByIdAsync(QueryParsing.ParseLong(id, "member id"), cancellationToken));
}
