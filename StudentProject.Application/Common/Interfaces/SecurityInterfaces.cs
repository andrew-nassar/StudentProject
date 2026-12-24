using StudentProject.Domain.Entities;

namespace StudentProject.Application.Common.Interfaces;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

/// <summary>Encrypts secrets (e.g. YouTube refresh tokens) at rest.</summary>
public interface ISecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string protectedText);
}

public sealed record SessionPrincipal(Guid SessionId, Guid UserId, UserRole Role, Guid? TeacherId, string Username, Guid? GradeId = null);

public sealed record CreatedSession(Guid SessionId, string Token, string CsrfToken);

/// <summary>Server-side session lifecycle: one live session per user.</summary>
public interface ISessionService
{
    Task<CreatedSession> CreateAsync(UserRole role, Guid userId, Guid? teacherId, CancellationToken cancellationToken = default);
    Task<SessionPrincipal?> ValidateAsync(string token, CancellationToken cancellationToken = default);
    Task RevokeAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task RevokeAllForUserAsync(UserRole role, Guid userId, CancellationToken cancellationToken = default);
    /// <summary>Issues a fresh CSRF token for the session and returns the plain value.</summary>
    Task<string> RotateCsrfTokenAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<bool> ValidateCsrfTokenAsync(Guid sessionId, string? csrfToken, CancellationToken cancellationToken = default);
}

public static class UsernameRules
{
    public static string Normalize(string username) => username.Trim().ToUpperInvariant();
}
