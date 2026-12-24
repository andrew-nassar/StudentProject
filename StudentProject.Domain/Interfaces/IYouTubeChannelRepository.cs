using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface IYouTubeChannelRepository
{
    Task<TeacherYouTubeChannel?> GetByTeacherIdAsync(Guid teacherId, CancellationToken cancellationToken = default);
    Task UpsertAsync(TeacherYouTubeChannel channel, CancellationToken cancellationToken = default);
    Task DeleteByTeacherIdAsync(Guid teacherId, CancellationToken cancellationToken = default);
}
