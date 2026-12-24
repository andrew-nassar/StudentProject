using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface IVideoRepository
{
    Task<Video?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Video> Items, int TotalCount)> GetPagedByTeacherAsync(Guid teacherId, string? gradeName, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Video>> GetByTeacherAndGradeAsync(Guid teacherId, Guid gradeId, CancellationToken cancellationToken = default);
    Task AddAsync(Video video, CancellationToken cancellationToken = default);
    Task UpdateAsync(Video video, CancellationToken cancellationToken = default);
    Task DeleteAsync(Video video, CancellationToken cancellationToken = default);
}
