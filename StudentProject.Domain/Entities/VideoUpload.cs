namespace StudentProject.Domain.Entities;

public enum VideoUploadStatus
{
    Pending,
    Completed,
    Failed,
    Expired
}

/// <summary>
/// A resumable YouTube upload initiated from the platform. The file bytes go
/// directly from the browser to Google; only metadata lives here.
/// </summary>
public class VideoUpload
{
    public Guid Id { get; set; }
    public Guid TeacherId { get; set; }
    public Teacher Teacher { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string GradeName { get; set; } = string.Empty;
    public bool MadeForKids { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    /// <summary>Encrypted resumable-upload URL (capability URL), never logged.</summary>
    public string? EncryptedUploadUrl { get; set; }
    public VideoUploadStatus Status { get; set; } = VideoUploadStatus.Pending;
    public string? YouTubeVideoId { get; set; }
    public DateTime InitiatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
