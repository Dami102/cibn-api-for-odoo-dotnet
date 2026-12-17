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
    /// <summary>Get all account code records. Sends X-Total-Count; an empty page is 200 with [].</summary>
    /// <param name="page">Page number</param>
    /// <param name="limit">Items per page (default 10, maximum 500)</param>
    [HttpGet]
    [ProducesResponseType<List<AccountCode>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] int? page, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        var searchDto = new AccountCodeSearchDto
        {
            Page = QueryParsing.PageOrDefault(page),
            Limit = QueryParsing.LimitOrDefault(limit),
        };

        return this.OkPage(await accountCodes.GetAllAsync(searchDto, cancellationToken));
    }
}
