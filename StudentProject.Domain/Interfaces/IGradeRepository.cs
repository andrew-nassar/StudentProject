using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface IGradeRepository
{
    Task<Grade?> GetByNameAsync(string name, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Grade>> GetAllAsync(CancellationToken cancellationToken = default);
}
