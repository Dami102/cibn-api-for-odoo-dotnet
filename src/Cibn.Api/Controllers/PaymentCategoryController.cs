using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;
using Cibn.Api.Security;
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
    /// <summary>Get all payment category records.</summary>
    [HttpGet]
    [ProducesResponseType<List<PaymentCategory>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Ok(await categories.GetAllAsync(cancellationToken));
}
