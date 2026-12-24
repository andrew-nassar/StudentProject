using System.Collections.Generic;
using System.Threading.Tasks;
using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface IVideoRepository
{
    Task<Video?> GetByIdAsync(Guid id);
    Task<IEnumerable<Video>> GetByGradeAsync(Guid gradeId);
    Task<IEnumerable<Video>> GetByTeacherAsync(Guid teacherId);
    Task AddAsync(Video video);
    Task UpdateAsync(Video video);
    Task DeleteAsync(Guid id);
    IQueryable<Video> GetAllAsNoTracking();
}