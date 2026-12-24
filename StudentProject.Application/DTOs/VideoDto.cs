using System;

namespace StudentProject.Application.DTOs;

public class VideoDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string YouTubeUrl { get; set; } = string.Empty;
    public Guid GradeId { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}