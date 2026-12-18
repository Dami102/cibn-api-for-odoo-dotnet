using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;
using Cibn.Api.Security;
using Cibn.Api.Services;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cibn.Api.Controllers;

/// <summary>Payment category endpoints.</summary>
[ApiController]
[Route("api/paymentcategory")]
[Authorize(Policy = ReadAccess.Policy)]
public class PaymentCategoryController(ICibnPaymentCategoryService categories) : ControllerBase
{
    /// <summary>Get payment category records. Sends every category unless page or limit is given.</summary>
    /// <param name="page">Page number. Optional; with neither page nor limit, every category is sent</param>
    /// <param name="limit">Items per page (default 10 when page is given, maximum 500). Optional</param>
    /// <param name="sort">Sort direction: asc or desc (default desc)</param>
    [HttpGet]
    [ProducesResponseType<PagedResponse<PaymentCategory>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? page,
        [FromQuery] int? limit,
        [FromQuery] string? sort,
        CancellationToken cancellationToken) =>
        this.OkPage(await categories.GetAllAsync(page, limit, Sorting.ParseSort(sort), cancellationToken));
}
