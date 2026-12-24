using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface ITeacherRepository
{
    Task<Teacher?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Teacher?> GetByUsernameNormalizedAsync(string usernameNormalized, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Teacher> Items, int TotalCount)> GetPagedAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<bool> UsernameExistsAsync(string usernameNormalized, Guid? excludeTeacherId = null, CancellationToken cancellationToken = default);
    Task AddAsync(Teacher teacher, CancellationToken cancellationToken = default);
    Task UpdateAsync(Teacher teacher, CancellationToken cancellationToken = default);
}
