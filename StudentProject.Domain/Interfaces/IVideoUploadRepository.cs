using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface IVideoUploadRepository
{
    Task<VideoUpload?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VideoUpload>> GetByTeacherAsync(Guid teacherId, CancellationToken cancellationToken = default);
    /// <summary>Uploads initiated on the given UTC date, across all teachers (project quota).</summary>
    Task<int> CountInitiatedOnAsync(DateTime utcDate, CancellationToken cancellationToken = default);
    Task AddAsync(VideoUpload upload, CancellationToken cancellationToken = default);
    Task UpdateAsync(VideoUpload upload, CancellationToken cancellationToken = default);
}
