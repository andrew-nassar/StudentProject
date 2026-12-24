using System.Text.RegularExpressions;

namespace StudentProject.Application.Common.Models;

/// <summary>Extracts a YouTube video id from watch/share/embed/shorts URLs.</summary>
public static partial class YouTubeUrlParser
{
    [GeneratedRegex(@"(?:youtube\.com/(?:watch\?v=|embed/|shorts/|live/)|youtu\.be/)([A-Za-z0-9_-]{11})")]
    private static partial Regex VideoIdRegex();

    public static string? TryGetVideoId(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var match = VideoIdRegex().Match(url.Trim());
        return match.Success ? match.Groups[1].Value : null;
    }

    public static bool IsValid(string? url) => TryGetVideoId(url) is not null;

    public static string WatchUrl(string videoId) => $"https://www.youtube.com/watch?v={videoId}";
    public static string EmbedUrl(string videoId) => $"https://www.youtube-nocookie.com/embed/{videoId}";
}
