using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface IGradeRepository
{
    Task<Grade?> GetByIdAsync(Guid id);
    Task<IEnumerable<Grade>> GetAllAsync();
    Task<Grade?> GetByNameAsync(string name);
    Task AddAsync(Grade grade);
    Task UpdateAsync(Grade grade);
    Task DeleteAsync(Guid id);
}