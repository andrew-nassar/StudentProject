namespace StudentProject.Domain.Entities;

public class Student
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string UsernameNormalized { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public Guid GradeId { get; set; }
    public Grade Grade { get; set; } = null!;
    public Guid TeacherId { get; set; }
    public Teacher Teacher { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}
