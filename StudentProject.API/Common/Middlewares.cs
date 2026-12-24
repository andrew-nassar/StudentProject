using System.Text.Json;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.Common.Interfaces;

namespace StudentProject.API.Common;

/// <summary>Maps AppException hierarchy to the error envelope. No stack traces leak to clients.</summary>
public sealed class ExceptionEnvelopeMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionEnvelopeMiddleware> _logger;
    private readonly IWebHostEnvironment _environment;

    public ExceptionEnvelopeMiddleware(RequestDelegate next, ILogger<ExceptionEnvelopeMiddleware> logger, IWebHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (AppException ex)
        {
            await WriteErrorAsync(context, ex.StatusCode, ex.Code, ex.Message,
                ex is ValidationAppException validation ? validation.Errors : null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error {TraceId}", context.TraceIdentifier);
            var message = _environment.IsDevelopment() || _environment.IsEnvironment("Testing")
                ? $"حدث خطأ غير متوقع في الخادم ({ex.ToString()[..Math.Min(700, ex.ToString().Length)]})"
                : "حدث خطأ غير متوقع في الخادم";
            await WriteErrorAsync(context, 500, "INTERNAL_ERROR", message);
        }
    }

    internal static async Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        if (context.Response.HasStarted) return;
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        var payload = JsonSerializer.Serialize(
            ApiResponses.Error(message, code, errors),
            new JsonSerializerOptions { PropertyNamingPolicy = new FrontendJsonNamingPolicy(), DictionaryKeyPolicy = new FrontendJsonNamingPolicy() });
        await context.Response.WriteAsync(payload);
    }
}

/// <summary>Adds diagnosis/security headers to every API response.</summary>
public sealed class ResponseHeadersMiddleware
{
    private readonly RequestDelegate _next;
    public ResponseHeadersMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        var requestId = context.Request.Headers.TryGetValue("X-Request-Id", out var incoming) && incoming.Count > 0
            ? incoming.ToString()
            : context.TraceIdentifier;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Request-Id"] = requestId;
            context.Response.Headers["X-Api-Version"] = "1";
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.Headers["Cache-Control"] = "no-store";
            return Task.CompletedTask;
        });
        return _next(context);
    }
}

/// <summary>
/// CSRF protection: every state-changing request must carry the per-session
/// X-CSRF-TOKEN header. Login is exempt (no session exists yet); the Google
/// OAuth callback is a GET and is protected by the one-time state value instead.
/// </summary>
public sealed class CsrfMiddleware
{
    private readonly RequestDelegate _next;
    public CsrfMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, ISessionService sessions)
    {
        var method = context.Request.Method;
        var isStateChanging = HttpMethods.IsPost(method) || HttpMethods.IsPut(method) ||
                              HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);
        var path = context.Request.Path.Value ?? "";

        if (isStateChanging && path.StartsWith("/api", StringComparison.OrdinalIgnoreCase) &&
            !path.Equals("/api/v1/auth/login", StringComparison.OrdinalIgnoreCase) &&
            context.User.Identity?.IsAuthenticated == true)
        {
            var sessionClaim = context.User.FindFirst(CurrentUserAccessor.SessionIdClaim)?.Value;
            var csrfHeader = context.Request.Headers["X-CSRF-TOKEN"].FirstOrDefault();
            if (sessionClaim is null || !Guid.TryParse(sessionClaim, out var sessionId) ||
                !await sessions.ValidateCsrfTokenAsync(sessionId, csrfHeader))
            {
                await ExceptionEnvelopeMiddleware.WriteErrorAsync(context, 403, "CSRF_VALIDATION_FAILED",
                    "رمز الحماية من CSRF غير صالح أو مفقود");
                return;
            }
        }

        await _next(context);
    }
}
