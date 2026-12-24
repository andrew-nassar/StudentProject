using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface ISessionRepository
{
    Task<Session?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task<Session?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(Session session, CancellationToken cancellationToken = default);
    Task UpdateAsync(Session session, CancellationToken cancellationToken = default);
    /// <summary>Revokes every live session of the user (optionally keeping one).</summary>
    Task RevokeAllForUserAsync(UserRole role, Guid userId, Guid? exceptSessionId = null, CancellationToken cancellationToken = default);
}
