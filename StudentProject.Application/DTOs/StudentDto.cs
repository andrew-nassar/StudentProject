using System;

namespace StudentProject.Application.DTOs;

public class StudentDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public Guid GradeId { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}