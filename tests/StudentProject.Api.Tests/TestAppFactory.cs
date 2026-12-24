using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Infrastructure.Persistence;

namespace StudentProject.Api.Tests;

public sealed class FakeYouTubeService : IYouTubeService
{
    public const string ChannelId = "UC-teacher-channel";
    public bool IsConfigured => true;

    public string BuildAuthorizationUrl(string state) => $"https://fake-google.test/auth?state={state}";

    public Task<YouTubeTokenExchangeResult> ExchangeCodeAsync(string code, CancellationToken cancellationToken = default) =>
        Task.FromResult(new YouTubeTokenExchangeResult("refresh-token-123", "access-123"));

    public Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken cancellationToken = default) =>
        Task.FromResult("access-123");

    public Task<YouTubeChannelInfo> GetConnectedChannelAsync(string accessToken, CancellationToken cancellationToken = default) =>
        Task.FromResult(new YouTubeChannelInfo(ChannelId, "قناة المدرس"));

    public Task<YouTubeUploadInitiation> InitiateResumableUploadAsync(string accessToken, YouTubeUploadRequest request, string? origin, CancellationToken cancellationToken = default) =>
        Task.FromResult(new YouTubeUploadInitiation("https://upload.fake.test/session/abc"));

    public Task<YouTubeVideoInfo?> GetVideoAsync(string accessToken, string videoId, CancellationToken cancellationToken = default)
    {
        var info = videoId switch
        {
            "otherChannelVideo" => new YouTubeVideoInfo(videoId, "UC-other", "x", "unlisted", "processed"),
            "privateVideo" => new YouTubeVideoInfo(videoId, ChannelId, "x", "private", "processed"),
            _ => new YouTubeVideoInfo(videoId, ChannelId, "x", "unlisted", "processed")
        };
        return Task.FromResult<YouTubeVideoInfo?>(info);
    }

    public Task RevokeTokenAsync(string token, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public sealed class TestAppFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly int _dailyUploadQuota;

    public TestAppFactory()
        : this(100)
    {
    }

    public TestAppFactory(int dailyUploadQuota)
    {
        _dailyUploadQuota = dailyUploadQuota;
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    public HttpClient CreateApiClient()
    {
        var client = CreateDefaultClient(new CookieJarHandler());
        client.BaseAddress = new Uri("http://localhost");
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        var testKey = Convert.ToBase64String(new byte[32].Select((_, i) => (byte)(i + 1)).ToArray());
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Data Source=:memory:",
                ["Security:CookieSecure"] = "false",
                ["Security:RequireHttps"] = "false",
                ["Security:PasswordHashIterations"] = "1000",
                ["Security:AllowedOrigins:0"] = "http://localhost:5173",
                ["Admin:Username"] = "rootadmin",
                ["Admin:Password"] = "AdminPass123",
                ["Admin:FullName"] = "Administrator",
                ["YouTube:ClientId"] = "test-client",
                ["YouTube:ClientSecret"] = "test-secret",
                ["YouTube:RedirectUri"] = "http://localhost/api/v1/teacher/youtube/callback",
                ["YouTube:TokenEncryptionKey"] = testKey,
                ["YouTube:DailyUploadQuota"] = _dailyUploadQuota.ToString()
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<StudentProjectDbContext>>();
            services.RemoveAll<StudentProjectDbContext>();
            services.AddDbContext<StudentProjectDbContext>(options => options.UseSqlite(_connection));

            services.RemoveAll<IYouTubeService>();
            services.AddSingleton<IYouTubeService, FakeYouTubeService>();
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _connection.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Minimal cookie jar handler: keeps the sp_session cookie between requests.</summary>
public sealed class CookieJarHandler : DelegatingHandler
{
    private string? _cookie;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_cookie is not null)
            request.Headers.Add("Cookie", _cookie);

        var response = await base.SendAsync(request, cancellationToken);

        if (response.Headers.TryGetValues("Set-Cookie", out var values))
            _cookie = string.Join("; ", values.Select(v => v.Split(';')[0].Trim()));

        return response;
    }
}
