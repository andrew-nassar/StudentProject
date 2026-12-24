using StudentProject.Domain.Entities;

namespace StudentProject.Application.DTOs;

public static class EntityMappings
{
    public static TeacherDto ToDto(this Teacher t) =>
        new(t.Id, t.FullName, t.Username, t.IsActive, t.CreatedAt);

    public static StudentDto ToDto(this Student s) =>
        new(s.Id, s.FullName, s.Username, s.TeacherId, s.Grade.Name, s.GradeId, s.IsActive, s.CreatedAt);

    public static VideoDto ToDto(this Video v) => new(
        v.Id,
        v.Title,
        v.YouTubeUrl,
        v.YouTubeVideoId,
        v.YouTubeVideoId is null ? null : Common.Models.YouTubeUrlParser.EmbedUrl(v.YouTubeVideoId),
        v.TeacherId,
        v.Grade.Name,
        v.GradeId,
        v.IsActive,
        v.CreatedAt);
}

public sealed record LoginResponseDto(UserDto User, string CsrfToken);
public sealed record CsrfResponseDto(string CsrfToken);
public sealed record PromoteGradeResult(int MovedCount, string FromGrade, string ToGrade);
public sealed record DeactivateGradeResult(int StudentsDeactivated, string Grade);
