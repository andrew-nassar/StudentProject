using System.Text.Json.Serialization;

namespace StudentProject.Application.DTOs;

public sealed record VideoDto(
    Guid Id,
    string Title,
    [property: JsonPropertyName("youtubeUrl")] string YouTubeUrl,
    [property: JsonPropertyName("youtubeVideoId")] string? YouTubeVideoId,
    string? EmbedUrl,
    Guid TeacherId,
    string Grade,
    Guid GradeId,
    bool IsActive,
    DateTime CreatedAt);
