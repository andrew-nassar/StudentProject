using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface IAdminUserRepository
{
    Task<AdminUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AdminUser?> GetByUsernameNormalizedAsync(string usernameNormalized, CancellationToken cancellationToken = default);
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);
    Task AddAsync(AdminUser admin, CancellationToken cancellationToken = default);
    Task UpdateAsync(AdminUser admin, CancellationToken cancellationToken = default);
}
