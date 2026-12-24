namespace StudentProject.Application.DTOs;

public sealed record VideoDto(
    Guid Id,
    string Title,
    string YouTubeUrl,
    string? YouTubeVideoId,
    string? EmbedUrl,
    Guid TeacherId,
    string Grade,
    Guid GradeId,
    bool IsActive,
    DateTime CreatedAt);
