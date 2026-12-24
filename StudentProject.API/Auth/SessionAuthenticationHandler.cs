using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using StudentProject.API.Common;
using StudentProject.Application.Common.Interfaces;

namespace StudentProject.API.Auth;

/// <summary>
/// Cookie session authentication: reads the sp_session cookie, validates the
/// server-side session (revoked/expired/suspended accounts fail immediately),
/// and emits envelope-shaped 401/403 responses instead of empty ones.
/// </summary>
public sealed class SessionAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "SessionCookie";

    private readonly ISessionService _sessions;
    private readonly IOptions<AuthCookieOptions> _cookieOptions;

    public SessionAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ISessionService sessions,
        IOptions<AuthCookieOptions> cookieOptions)
        : base(options, logger, encoder)
    {
        _sessions = sessions;
        _cookieOptions = cookieOptions;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(_cookieOptions.Value.CookieName, out var token) ||
            string.IsNullOrWhiteSpace(token))
        {
            return AuthenticateResult.NoResult();
        }

        var principal = await _sessions.ValidateAsync(token);
        if (principal is null)
            return AuthenticateResult.Fail("Invalid or expired session.");

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, principal.UserId.ToString()),
            new(ClaimTypes.Name, principal.Username),
            new(ClaimTypes.Role, principal.Role.ToString()),
            new(CurrentUserAccessor.SessionIdClaim, principal.SessionId.ToString())
        };
        if (principal.TeacherId is not null)
            claims.Add(new Claim(CurrentUserAccessor.TeacherIdClaim, principal.TeacherId.Value.ToString()));
        if (principal.GradeId is not null)
            claims.Add(new Claim(CurrentUserAccessor.GradeIdClaim, principal.GradeId.Value.ToString()));

        var identity = new ClaimsIdentity(claims, SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        await ExceptionEnvelopeMiddleware.WriteErrorAsync(Response.HttpContext, 401, "UNAUTHORIZED", "غير مصرح بالدخول. سجل الدخول أولاً");
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        await ExceptionEnvelopeMiddleware.WriteErrorAsync(Response.HttpContext, 403, "FORBIDDEN", "لا تملك صلاحية تنفيذ هذا الإجراء");
    }
}
