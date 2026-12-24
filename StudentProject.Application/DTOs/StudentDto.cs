namespace StudentProject.Application.DTOs;

public sealed record StudentDto(
    Guid Id,
    string FullName,
    string Username,
    Guid TeacherId,
    string Grade,
    Guid GradeId,
    bool IsActive,
    DateTime CreatedAt);
