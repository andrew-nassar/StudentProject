using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface IYouTubeOAuthStateRepository
{
    Task<YouTubeOAuthState?> GetByStateHashAsync(string stateHash, CancellationToken cancellationToken = default);
    Task AddAsync(YouTubeOAuthState state, CancellationToken cancellationToken = default);
    Task UpdateAsync(YouTubeOAuthState state, CancellationToken cancellationToken = default);
}
