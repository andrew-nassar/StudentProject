using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using StudentProject.API.Auth;
using StudentProject.API.Common;
using StudentProject.Application;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Infrastructure;
using StudentProject.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// ---- Services ----
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.Configure<YouTubeOptions>(builder.Configuration.GetSection("YouTube"));
builder.Services.Configure<AuthCookieOptions>(builder.Configuration.GetSection("Security"));

// Fail fast: YouTube credentials without a valid encryption key would lose tokens.
var youTubeOptions = builder.Configuration.GetSection("YouTube").Get<YouTubeOptions>();
if (!string.IsNullOrWhiteSpace(youTubeOptions?.ClientId))
{
    if (string.IsNullOrWhiteSpace(youTubeOptions.TokenEncryptionKey) ||
        Convert.FromBase64String(youTubeOptions.TokenEncryptionKey ?? "").Length != 32)
    {
        throw new InvalidOperationException(
            "YouTube is configured (ClientId present) but YouTube:TokenEncryptionKey is missing or not a base64-encoded 32-byte key.");
    }
}

var securityOptions = builder.Configuration.GetSection("Security").Get<AuthCookieOptions>() ?? new AuthCookieOptions();
var allowedOrigins = (securityOptions.AllowedOrigins is { Length: > 0 }
    ? securityOptions.AllowedOrigins
    : new[] { "http://localhost:5173", "http://localhost:3000" });

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = new FrontendJsonNamingPolicy();
        options.JsonSerializerOptions.DictionaryKeyPolicy = new FrontendJsonNamingPolicy();
        options.JsonSerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
    });

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info = new Microsoft.OpenApi.Models.OpenApiInfo
        {
            Title = "Student Project API",
            Version = "v1",
            Description = "منصة إدارة طلاب الدروس: جلسات آمنة بالكوكيز، مدرسون وطلاب وفيديوهات يوتيوب (unlisted) تُرفع مباشرة من المتصفح إلى قناة كل مدرس. المصادقة: كوكي sp_session (HttpOnly) + هيدر X-CSRF-TOKEN للطلبات المعدّلة. كل الردود على شكل { success, message, data } / { success:false, message, code, errors }."
        };
        document.Components ??= new Microsoft.OpenApi.Models.OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, Microsoft.OpenApi.Models.OpenApiSecurityScheme>();
        document.Components.SecuritySchemes["sessionCookie"] = new Microsoft.OpenApi.Models.OpenApiSecurityScheme
        {
            Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
            Name = securityOptions.CookieName,
            In = Microsoft.OpenApi.Models.ParameterLocation.Cookie,
            Description = "Session cookie issued by POST /api/v1/auth/login"
        };
        return Task.CompletedTask;
    });
});

builder.Services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, SessionAuthenticationHandler>(
        SessionAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowCredentials()
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
            .WithHeaders("Content-Type", "Accept", "X-CSRF-TOKEN", "X-Request-Id");
    });
});

// Login throttling per IP; the durable lockout (5 failures / 15 min) lives in the Login handler.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        await ExceptionEnvelopeMiddleware.WriteErrorAsync(context.HttpContext, 429, "RATE_LIMITED",
            "محاولات دخول كثيرة. انتظر قليلاً ثم حاول مرة أخرى");
    };
    options.AddPolicy("login", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 100,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});

var app = builder.Build();

// ---- Database init: grades + single admin from environment variables ----
using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<DbInitializer>();
    await initializer.InitializeAsync(
        app.Configuration.GetValue<string>("Admin:Username"),
        app.Configuration.GetValue<string>("Admin:Password"),
        app.Configuration.GetValue<string>("Admin:FullName"));
}

// ---- Pipeline ----
app.UseMiddleware<ExceptionEnvelopeMiddleware>();
app.UseMiddleware<ResponseHeadersMiddleware>();

if (securityOptions.UseForwardedHeaders)
{
    app.UseForwardedHeaders(new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
    });
}

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

var requireHttps = builder.Configuration.GetValue<bool?>("Security:RequireHttps")
    ?? (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"));
if (requireHttps)
    app.UseHttpsRedirection();

app.UseRouting();
app.UseCors("frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<CsrfMiddleware>();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program { }
