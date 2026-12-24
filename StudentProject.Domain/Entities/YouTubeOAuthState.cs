namespace StudentProject.Domain.Entities;

/// <summary>One-time OAuth state linking a Google consent flow to a teacher session.</summary>
public class YouTubeOAuthState
{
    public Guid Id { get; set; }
    public string StateHash { get; set; } = string.Empty;
    public Guid TeacherId { get; set; }
    public Guid SessionId { get; set; }
    /// <summary>Frontend URL to redirect to after callback, when allow-listed.</summary>
    public string? ReturnUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}
