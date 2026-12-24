namespace StudentProject.Domain.Entities;

/// <summary>Single system administrator, bootstrapped from environment variables.</summary>
public class AdminUser
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string UsernameNormalized { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
