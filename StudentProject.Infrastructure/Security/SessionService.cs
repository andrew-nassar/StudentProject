using System.Security.Cryptography;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Infrastructure.Security;

public sealed class SessionService : ISessionService
{
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(7);

    private readonly ISessionRepository _sessions;
    private readonly IAdminUserRepository _admins;
    private readonly ITeacherRepository _teachers;
    private readonly IStudentRepository _students;
    private readonly TimeProvider _clock;

    public SessionService(
        ISessionRepository sessions,
        IAdminUserRepository admins,
        ITeacherRepository teachers,
        IStudentRepository students,
        TimeProvider clock)
    {
        _sessions = sessions;
        _admins = admins;
        _teachers = teachers;
        _students = students;
        _clock = clock;
    }

    public async Task<CreatedSession> CreateAsync(UserRole role, Guid userId, Guid? teacherId, CancellationToken cancellationToken = default)
    {
        // Single live session per user: signing in on a second device kills the first.
        await _sessions.RevokeAllForUserAsync(role, userId, null, cancellationToken);

        var now = _clock.GetUtcNow().UtcDateTime;
        var token = Base64UrlRandom();
        var csrfToken = Base64UrlRandom();

        var session = new Session
        {
            Id = Guid.NewGuid(),
            TokenHash = HashToken(token),
            CsrfTokenHash = HashToken(csrfToken),
            UserRole = role,
            UserId = userId,
            TeacherId = teacherId,
            CreatedAt = now,
            ExpiresAt = now.Add(SessionLifetime),
            LastSeenAt = now
        };
        await _sessions.AddAsync(session, cancellationToken);

        return new CreatedSession(session.Id, token, csrfToken);
    }

    public async Task<SessionPrincipal?> ValidateAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;

        var session = await _sessions.GetByTokenHashAsync(HashToken(token), cancellationToken);
        if (session is null || session.IsRevoked) return null;

        var now = _clock.GetUtcNow().UtcDateTime;
        if (session.ExpiresAt <= now) return null;

        // A suspended account is kicked out immediately, on the very next request.
        string username;
        bool isActive;
        Guid? gradeId = null;
        switch (session.UserRole)
        {
            case UserRole.Admin:
                var admin = await _admins.GetByIdAsync(session.UserId, cancellationToken);
                if (admin is null) return null;
                username = admin.Username; isActive = admin.IsActive;
                break;
            case UserRole.Teacher:
                var teacher = await _teachers.GetByIdAsync(session.UserId, cancellationToken);
                if (teacher is null) return null;
                username = teacher.Username; isActive = teacher.IsActive;
                break;
            default:
                var student = await _students.GetByIdAsync(session.UserId, cancellationToken);
                if (student is null) return null;
                username = student.Username; isActive = student.IsActive; gradeId = student.GradeId;
                break;
        }

        if (!isActive)
        {
            session.RevokedAt = now;
            await _sessions.UpdateAsync(session, cancellationToken);
            return null;
        }

        if ((now - session.LastSeenAt).TotalMinutes >= 1)
        {
            session.LastSeenAt = now;
            await _sessions.UpdateAsync(session, cancellationToken);
        }

        return new SessionPrincipal(session.Id, session.UserId, session.UserRole, session.TeacherId, username, gradeId);
    }

    public async Task RevokeAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var session = await _sessions.GetByIdAsync(sessionId, cancellationToken);
        if (session is not null && !session.IsRevoked)
        {
            session.RevokedAt = _clock.GetUtcNow().UtcDateTime;
            await _sessions.UpdateAsync(session, cancellationToken);
        }
    }

    public async Task RevokeAllForUserAsync(UserRole role, Guid userId, CancellationToken cancellationToken = default) =>
        await _sessions.RevokeAllForUserAsync(role, userId, null, cancellationToken);

    public async Task<string> RotateCsrfTokenAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var session = await _sessions.GetByIdAsync(sessionId, cancellationToken)
            ?? throw new InvalidOperationException("Session not found.");
        var csrfToken = Base64UrlRandom();
        session.CsrfTokenHash = HashToken(csrfToken);
        await _sessions.UpdateAsync(session, cancellationToken);
        return csrfToken;
    }

    public async Task<bool> ValidateCsrfTokenAsync(Guid sessionId, string? csrfToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(csrfToken)) return false;
        var session = await _sessions.GetByIdAsync(sessionId, cancellationToken);
        if (session?.CsrfTokenHash is null) return false;
        var presented = HashToken(csrfToken);
        return CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(presented),
            System.Text.Encoding.UTF8.GetBytes(session.CsrfTokenHash));
    }

    internal static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));

    internal static string Base64UrlRandom()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
