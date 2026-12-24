using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.Common.Interfaces;

namespace StudentProject.Infrastructure.YouTube;

/// <summary>
/// YouTube Data API v3 client (Google OAuth2 + resumable uploads).
/// Docs: https://developers.google.com/youtube/v3/docs
/// Scopes (least privilege that covers upload + verify):
///   - https://www.googleapis.com/auth/youtube.upload  (insert videos on the channel)
///   - https://www.googleapis.com/auth/youtube.readonly (channels.list mine, videos.list verify)
/// Tokens are only ever used server-side and never logged.
/// </summary>
public sealed class YouTubeService : IYouTubeService
{
    private const string ApiBase = "https://www.googleapis.com/youtube/v3";
    private const string UploadBase = "https://www.googleapis.com/upload/youtube/v3";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string AuthEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string RevokeEndpoint = "https://oauth2.googleapis.com/revoke";

    // Minimal scopes: upload to the teacher's own channel + read back channel/videos for verification.
    private static readonly string[] Scopes =
    {
        "https://www.googleapis.com/auth/youtube.upload",
        "https://www.googleapis.com/auth/youtube.readonly"
    };

    private readonly HttpClient _http;
    private readonly YouTubeOptions _options;

    public YouTubeService(HttpClient http, IOptions<YouTubeOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.ClientId) &&
        !string.IsNullOrWhiteSpace(_options.ClientSecret) &&
        !string.IsNullOrWhiteSpace(_options.RedirectUri);

    public string BuildAuthorizationUrl(string state)
    {
        EnsureConfigured();
        var query = new Dictionary<string, string>
        {
            ["client_id"] = _options.ClientId!,
            ["redirect_uri"] = _options.RedirectUri!,
            ["response_type"] = "code",
            ["scope"] = string.Join(" ", Scopes),
            ["access_type"] = "offline",
            ["prompt"] = "consent",
            ["include_granted_scopes"] = "false",
            ["state"] = state
        };
        var qs = string.Join("&", query.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        return $"{AuthEndpoint}?{qs}";
    }

    public async Task<YouTubeTokenExchangeResult> ExchangeCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        var form = new Dictionary<string, string>
        {
            ["code"] = code,
            ["client_id"] = _options.ClientId!,
            ["client_secret"] = _options.ClientSecret!,
            ["redirect_uri"] = _options.RedirectUri!,
            ["grant_type"] = "authorization_code"
        };
        var tokens = await PostTokenFormAsync(form, cancellationToken);
        var refreshToken = tokens.RefreshToken
            ?? throw new YouTubeApiException("YOUTUBE_REAUTH_REQUIRED", "لم يتم استلام refresh token من Google. أعد ربط القناة", 409);
        return new YouTubeTokenExchangeResult(refreshToken, tokens.AccessToken);
    }

    public async Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        var form = new Dictionary<string, string>
        {
            ["refresh_token"] = refreshToken,
            ["client_id"] = _options.ClientId!,
            ["client_secret"] = _options.ClientSecret!,
            ["grant_type"] = "refresh_token"
        };
        var tokens = await PostTokenFormAsync(form, cancellationToken);
        return tokens.AccessToken
            ?? throw new YouTubeApiException("YOUTUBE_UPSTREAM_ERROR", "لم يتم استلام access token من Google", 502);
    }

    public async Task<YouTubeChannelInfo> GetConnectedChannelAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        var json = await GetJsonAsync($"{ApiBase}/channels?part=snippet&mine=true", accessToken, cancellationToken);
        var items = json.RootElement.GetProperty("items");
        if (items.GetArrayLength() == 0)
            throw new YouTubeApiException("YOUTUBE_NO_CHANNEL", "الحساب المرتبط ليس لديه قناة يوتيوب", 409);
        var first = items[0];
        var channelId = first.GetProperty("id").GetString() ?? "";
        var title = first.GetProperty("snippet").GetProperty("title").GetString() ?? "";
        return new YouTubeChannelInfo(channelId, title);
    }

    public async Task<YouTubeUploadInitiation> InitiateResumableUploadAsync(
        string accessToken, YouTubeUploadRequest request, string? origin, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();

        // Resumable upload initiation: https://developers.google.com/youtube/v3/guides/uploading_a_video
        var body = new
        {
            snippet = new
            {
                title = request.Title,
                categoryId = "27" // Education
            },
            status = new
            {
                privacyStatus = "unlisted",
                selfDeclaredMadeForKids = request.MadeForKids
            }
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{UploadBase}/videos?uploadType=resumable&part=snippet,status");
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        httpRequest.Headers.TryAddWithoutValidation("X-Upload-Content-Type", request.ContentType);
        httpRequest.Headers.TryAddWithoutValidation("X-Upload-Content-Length", request.ContentLength.ToString());
        if (!string.IsNullOrWhiteSpace(origin))
            httpRequest.Headers.TryAddWithoutValidation("Origin", origin);
        httpRequest.Content = JsonContent.Create(body);

        using var response = await _http.SendAsync(httpRequest, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw await MapErrorAsync(response, cancellationToken);

        var uploadUrl = response.Headers.Location?.ToString()
            ?? throw new YouTubeApiException("YOUTUBE_UPSTREAM_ERROR", "لم ترجع Google رابط رفع صالح", 502);
        return new YouTubeUploadInitiation(uploadUrl);
    }

    public async Task<YouTubeVideoInfo?> GetVideoAsync(string accessToken, string videoId, CancellationToken cancellationToken = default)
    {
        var json = await GetJsonAsync($"{ApiBase}/videos?part=snippet,status&id={Uri.EscapeDataString(videoId)}", accessToken, cancellationToken);
        var items = json.RootElement.GetProperty("items");
        if (items.GetArrayLength() == 0) return null;
        var first = items[0];
        var snippet = first.GetProperty("snippet");
        var status = first.GetProperty("status");
        return new YouTubeVideoInfo(
            first.GetProperty("id").GetString() ?? videoId,
            snippet.TryGetProperty("channelId", out var ch) ? ch.GetString() ?? "" : "",
            snippet.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "",
            status.TryGetProperty("privacyStatus", out var p) ? p.GetString() ?? "" : "",
            status.TryGetProperty("uploadStatus", out var u) ? u.GetString() ?? "" : "");
    }

    public async Task RevokeTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        using var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = token });
        using var response = await _http.PostAsync(RevokeEndpoint, content, cancellationToken);
        // Best-effort only; callers ignore failures.
        _ = response.IsSuccessStatusCode;
    }

    private async Task<(string? AccessToken, string? RefreshToken)> PostTokenFormAsync(Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(form);
        using var response = await _http.PostAsync(TokenEndpoint, content, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw await MapTokenErrorAsync(response, cancellationToken);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = json.RootElement;
        var access = root.TryGetProperty("access_token", out var a) ? a.GetString() : null;
        var refresh = root.TryGetProperty("refresh_token", out var r) ? r.GetString() : null;
        return (access, refresh);
    }

    private async Task<JsonDocument> GetJsonAsync(string url, string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw await MapErrorAsync(response, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonDocument.Parse(text);
    }

    private static async Task<YouTubeApiException> MapTokenErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        // invalid_grant => the teacher revoked access or the refresh token expired.
        if (text.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase))
            return YouTubeApiException.ReauthRequired();
        return new YouTubeApiException("YOUTUBE_UPSTREAM_ERROR", "خطأ من Google أثناء تبادل التوكن", 502);
    }

    private static async Task<YouTubeApiException> MapErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        var reason = "";
        try
        {
            using var json = JsonDocument.Parse(text);
            var errors = json.RootElement.GetProperty("error").GetProperty("errors");
            if (errors.GetArrayLength() > 0)
                reason = errors[0].TryGetProperty("reason", out var r) ? r.GetString() ?? "" : "";
        }
        catch { /* non-JSON error body */ }

        if (reason is "quotaExceeded" or "dailyLimitExceeded" || (int)response.StatusCode == 429)
            return YouTubeApiException.QuotaExceeded();
        if ((int)response.StatusCode == 401)
            return YouTubeApiException.ReauthRequired();

        return new YouTubeApiException(
            "YOUTUBE_UPSTREAM_ERROR",
            $"خطأ من YouTube API ({(int)response.StatusCode})",
            502);
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured) throw YouTubeApiException.NotConfigured();
    }
}
