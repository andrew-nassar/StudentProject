namespace StudentProject.Application.DTOs;

public sealed record UserDto(Guid Id, string Username, string FullName, string Role);
