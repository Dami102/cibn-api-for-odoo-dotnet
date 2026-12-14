using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Cibn.Api.Controllers;

/// <summary>Authentication related endpoints.</summary>
[ApiController]
[Route("api/auth")]
public class AuthController(ICibnAuthService auth) : ControllerBase
{
    /// <summary>User login.</summary>
    [HttpPost("login")]
    [ProducesResponseType<LoginResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Login([FromBody] LoginDto? body, CancellationToken cancellationToken) =>
        Ok(await auth.LoginAsync(body ?? new LoginDto(), cancellationToken));

    /// <summary>User registration.</summary>
    [HttpPost("register")]
    [ProducesResponseType<RegisterResponseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] RegisterDto? body, CancellationToken cancellationToken)
    {
        var member = await auth.RegisterAsync(body ?? new RegisterDto(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, member);
    }

    /// <summary>Refresh access token.</summary>
    [HttpPost("refresh-token")]
    [ProducesResponseType<LoginResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponseDto>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenDto? body, CancellationToken cancellationToken) =>
        Ok(await auth.RefreshTokenAsync(body ?? new RefreshTokenDto(), cancellationToken));
}
