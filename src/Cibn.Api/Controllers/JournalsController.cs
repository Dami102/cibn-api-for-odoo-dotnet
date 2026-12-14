using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Exceptions;
using Cibn.Api.Services;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cibn.Api.Controllers;

/// <summary>Journal endpoints.</summary>
[ApiController]
[Route("api/journals")]
public class JournalsController(ICibnJournalService journals) : ControllerBase
{
    /// <summary>Get all journals.</summary>
    /// <remarks>
    /// This listing does not require authentication, exactly like the original API (its sibling endpoints do).
    /// </remarks>
    /// <param name="searchDto">journalId, memberNo, dc, payMethod, postFlag filter the result; page and limit page it.</param>
    [HttpGet]
    [ProducesResponseType<List<JournalResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAll([FromQuery] JournalSearchDto searchDto, CancellationToken cancellationToken)
    {
        searchDto.Page = QueryParsing.PageOrDefault(searchDto.Page);
        searchDto.Limit = QueryParsing.LimitOrDefault(searchDto.Limit);

        var result = await journals.GetAllJournalsAsync(searchDto, cancellationToken);
        return result.Count == 0 ? throw new HttpException("No journals found", 404) : Ok(result);
    }

    /// <summary>Search journals.</summary>
    /// <param name="term">Search term for journal ID, member number, description, receipt number, or payment reference</param>
    [HttpGet("search")]
    [Authorize]
    [ProducesResponseType<List<JournalResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Search([FromQuery] string? term, CancellationToken cancellationToken)
    {
        var result = await journals.SearchJournalsAsync(term, cancellationToken);
        return result.Count == 0 ? throw new HttpException("No journals found", 404) : Ok(result);
    }

    /// <summary>Get journal by sequence number.</summary>
    /// <param name="seqno">Journal sequence number</param>
    [HttpGet("{seqno}")]
    [Authorize]
    [ProducesResponseType<JournalDetailedResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBySeqno(string seqno, CancellationToken cancellationToken) =>
        Ok(await journals.GetJournalBySeqnoAsync(seqno, cancellationToken));
}
