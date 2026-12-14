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

/// <summary>Account code endpoints.</summary>
[ApiController]
[Route("api/accountcode")]
[Authorize(Policy = ReadAccess.Policy)]
public class AccountCodeController(ICibnAccountCodeService accountCodes) : ControllerBase
{
    /// <summary>Get all account code records.</summary>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page</param>
    [HttpGet]
    [ProducesResponseType<List<AccountCode>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAll([FromQuery] int? page, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        var searchDto = new AccountCodeSearchDto
        {
            Page = QueryParsing.PageOrDefault(page),
            Limit = QueryParsing.LimitOrDefault(limit),
        };

        var result = await accountCodes.GetAllAsync(searchDto, cancellationToken);
        return result.Count == 0
            ? throw new HttpException(CriteriaMessage.NotFound("Account Codes", searchDto.Page, searchDto.Limit), 404)
            : Ok(result);
    }
}
