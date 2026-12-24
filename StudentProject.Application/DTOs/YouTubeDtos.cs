namespace StudentProject.Application.DTOs;

public sealed record YouTubeStatusDto(bool Connected, string? ChannelId, string? ChannelTitle, DateTime? ConnectedAt);
public sealed record ConnectYouTubeResult(string AuthorizationUrl);
public sealed record InitiateUploadResult(Guid UploadId, string UploadUrl, DateTime ExpiresAt);
public sealed record VideoUploadDto(
    Guid Id,
    string Title,
    string Grade,
    bool MadeForKids,
    string Status,
    string? YouTubeVideoId,
    DateTime InitiatedAt,
    DateTime ExpiresAt,
    DateTime? CompletedAt);
