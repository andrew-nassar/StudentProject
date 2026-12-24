namespace StudentProject.Application.DTOs;

public sealed record TeacherDto(Guid Id, string FullName, string Username, bool IsActive, DateTime CreatedAt);
