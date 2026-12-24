using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using StudentProject.API.Common;
using StudentProject.Application.Auth;
using StudentProject.Application.DTOs;

namespace StudentProject.API.Controllers;

public sealed record LoginRequest(string Username, string Password);

[Route("api/v1/auth")]
public sealed class AuthController : ApiControllerBase
{
    private readonly IMediator _mediator;
    private readonly IOptions<AuthCookieOptions> _cookieOptions;

    public AuthController(IMediator mediator, IOptions<AuthCookieOptions> cookieOptions)
    {
        _mediator = mediator;
        _cookieOptions = cookieOptions;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [ProducesResponseType(typeof(ApiResponse<LoginResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new LoginCommand(request.Username, request.Password), cancellationToken);
        Response.Cookies.Append(_cookieOptions.Value.CookieName, result.SessionToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = _cookieOptions.Value.CookieSecure,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = TimeSpan.FromDays(7),
            IsEssential = true
        });
        return Success(new LoginResponseDto(result.User, result.CsrfToken), "تم تسجيل الدخول بنجاح");
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var current = CurrentUserAccessor.Get(HttpContext);
        await _mediator.Send(new LogoutCommand(current.SessionId), cancellationToken);
        Response.Cookies.Delete(_cookieOptions.Value.CookieName, CookieOptionsForDelete());
        return Success<object?>(null, "تم تسجيل الخروج");
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var current = CurrentUserAccessor.Get(HttpContext);
        var me = await _mediator.Send(new GetMeQuery(current.Role, current.UserId), cancellationToken);
        return Success(me);
    }

    [HttpGet("csrf")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<CsrfResponseDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Csrf(CancellationToken cancellationToken)
    {
        var current = CurrentUserAccessor.Get(HttpContext);
        var result = await _mediator.Send(new GetCsrfTokenQuery(current.SessionId), cancellationToken);
        return Success(result);
    }

    private CookieOptions CookieOptionsForDelete() => new()
    {
        HttpOnly = true,
        Secure = _cookieOptions.Value.CookieSecure,
        SameSite = SameSiteMode.Lax,
        Path = "/"
    };
}
