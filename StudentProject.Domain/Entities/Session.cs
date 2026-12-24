namespace StudentProject.Domain.Entities;

public enum UserRole
{
    Admin,
    Teacher,
    Student
}

/// <summary>
/// Server-side session. The browser only holds a random token in an
/// HttpOnly cookie; the database stores its SHA-256 hash.
/// </summary>
public class Session
{
    public Guid Id { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    /// <summary>SHA-256 hash of the CSRF token issued for this session.</summary>
    public string? CsrfTokenHash { get; set; }
    public UserRole UserRole { get; set; }
    public Guid UserId { get; set; }
    /// <summary>For students: the teacher they belong to. Otherwise null.</summary>
    public Guid? TeacherId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAt { get; set; }
    public bool IsRevoked => RevokedAt is not null;
}
