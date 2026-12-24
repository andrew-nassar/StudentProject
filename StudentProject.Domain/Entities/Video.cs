namespace StudentProject.Domain.Entities;

public class Video
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    /// <summary>Full watch URL, e.g. https://www.youtube.com/watch?v=...</summary>
    public string YouTubeUrl { get; set; } = string.Empty;
    /// <summary>YouTube video id when known (uploads and parsed manual links).</summary>
    public string? YouTubeVideoId { get; set; }
    public Guid GradeId { get; set; }
    public Grade Grade { get; set; } = null!;
    public Guid TeacherId { get; set; }
    public Teacher Teacher { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
