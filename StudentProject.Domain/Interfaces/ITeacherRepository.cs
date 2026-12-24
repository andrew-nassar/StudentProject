using System.Collections.Generic;
using System.Threading.Tasks;
using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface ITeacherRepository
{
    Task<Teacher?> GetByIdAsync(Guid id);
    Task<IEnumerable<Teacher>> GetAllAsync();
    Task<Teacher?> GetByUsernameAsync(string username);
    Task AddAsync(Teacher teacher);
    Task UpdateAsync(Teacher teacher);
    Task DeleteAsync(Guid id);
    IQueryable<Teacher> GetAllAsNoTracking();
}