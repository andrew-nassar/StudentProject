namespace StudentProject.Application.Common.Interfaces;

public sealed record YouTubeTokenExchangeResult(string RefreshToken, string? AccessToken);
public sealed record YouTubeChannelInfo(string ChannelId, string Title);
public sealed record YouTubeUploadRequest(string Title, bool MadeForKids, string ContentType, long ContentLength);
public sealed record YouTubeUploadInitiation(string UploadUrl);
public sealed record YouTubeVideoInfo(string Id, string ChannelId, string Title, string PrivacyStatus, string UploadStatus);

/// <summary>
/// Abstraction over the YouTube Data API v3 + Google OAuth2.
/// Implementations must never log or return tokens to the browser.
/// </summary>
public interface IYouTubeService
{
    bool IsConfigured { get; }
    string BuildAuthorizationUrl(string state);
    Task<YouTubeTokenExchangeResult> ExchangeCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken cancellationToken = default);
    Task<YouTubeChannelInfo> GetConnectedChannelAsync(string accessToken, CancellationToken cancellationToken = default);
    Task<YouTubeUploadInitiation> InitiateResumableUploadAsync(string accessToken, YouTubeUploadRequest request, string? origin, CancellationToken cancellationToken = default);
    Task<YouTubeVideoInfo?> GetVideoAsync(string accessToken, string videoId, CancellationToken cancellationToken = default);
    Task RevokeTokenAsync(string token, CancellationToken cancellationToken = default);
}

/// <summary>Bound from the "YouTube" configuration section. No secrets here.</summary>
public sealed class YouTubeOptions
{
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    /// <summary>OAuth redirect URI registered in Google Cloud, e.g. https://app.example.com/api/v1/teacher/youtube/callback</summary>
    public string? RedirectUri { get; set; }
    /// <summary>Base64-encoded 32-byte key used to encrypt refresh tokens at rest.</summary>
    public string? TokenEncryptionKey { get; set; }
    /// <summary>Project-wide daily upload quota (YouTube default is 100 uploads/day).</summary>
    public int DailyUploadQuota { get; set; } = 100;
}
