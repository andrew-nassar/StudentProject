using System;
using System.ComponentModel.DataAnnotations;

namespace StudentProject.Domain.Entities;

public class Video
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string YouTubeUrl { get; set; } = string.Empty;

    public Guid GradeId { get; set; }

    public Grade Grade { get; set; } = null!;

    public Guid TeacherId { get; set; }

    public Teacher Teacher { get; set; } = null!;

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}