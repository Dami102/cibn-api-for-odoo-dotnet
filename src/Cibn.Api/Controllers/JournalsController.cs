using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Security;
using Cibn.Api.Services;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cibn.Api.Controllers;

/// <summary>Journal endpoints.</summary>
[ApiController]
[Route("api/journals")]
[Authorize(Policy = ReadAccess.Policy)]
public class JournalsController(ICibnJournalService journals) : ControllerBase
{
    /// <summary>Get all journals, ordered by sequence number.</summary>
    /// <param name="searchDto">journalId, memberNo, dc, payMethod, postFlag filter the result; page and limit page it (default 10, maximum 500).</param>
    /// <param name="sort">Sort direction: asc or desc (default desc)</param>
    [HttpGet]
    [ProducesResponseType<PagedResponse<JournalResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll([FromQuery] JournalSearchDto searchDto, [FromQuery] string? sort, CancellationToken cancellationToken)
    {
        searchDto.Page = QueryParsing.PageOrDefault(searchDto.Page);
        searchDto.Limit = QueryParsing.LimitOrDefault(searchDto.Limit);
        searchDto.Sort = Sorting.ParseSort(sort);

        return this.OkPage(await journals.GetAllJournalsAsync(searchDto, cancellationToken));
    }

    /// <summary>Search journals.</summary>
    /// <param name="term">Search term for journal ID, member number, description, receipt number, or payment reference</param>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page (default 100, maximum 500)</param>
    /// <param name="sort">Sort direction: asc or desc (default desc)</param>
    [HttpGet("search")]
    [ProducesResponseType<PagedResponse<JournalResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Search(
        [FromQuery] string? term,
        [FromQuery] int? page,
        [FromQuery] int? limit,
        [FromQuery] string? sort,
        CancellationToken cancellationToken) =>
        this.OkPage(await journals.SearchJournalsAsync(
            QueryParsing.RequireTerm(term),
            QueryParsing.PageOrDefault(page),
            QueryParsing.LimitOrDefault(limit, QueryParsing.DefaultSearchLimit),
            Sorting.ParseSort(sort),
            cancellationToken));

    /// <summary>Get journal by sequence number.</summary>
    /// <param name="seqno">Journal sequence number</param>
    [HttpGet("{seqno}")]
    [ProducesResponseType<JournalDetailedResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBySeqno(string seqno, CancellationToken cancellationToken) =>
        Ok(await journals.GetJournalBySeqnoAsync(seqno, cancellationToken));
}
