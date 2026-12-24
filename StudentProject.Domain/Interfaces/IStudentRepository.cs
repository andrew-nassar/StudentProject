using System.Collections.Generic;
using System.Threading.Tasks;
using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface IStudentRepository
{
    Task<Student?> GetByIdAsync(Guid id);
    Task<IEnumerable<Student>> GetAllAsync();
    Task<IEnumerable<Student>> GetByGradeAsync(Guid gradeId);
    Task AddAsync(Student student);
    Task UpdateAsync(Student student);
    Task DeleteAsync(Guid id);
    IQueryable<Student> GetAllAsNoTracking();
}