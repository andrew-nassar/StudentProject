using Microsoft.EntityFrameworkCore;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Infrastructure.Persistence;

public sealed class GradeRepository : IGradeRepository
{
    private readonly StudentProjectDbContext _db;
    public GradeRepository(StudentProjectDbContext db) => _db = db;

    public async Task<Grade?> GetByNameAsync(string name, CancellationToken cancellationToken = default) =>
        await _db.Grades.AsNoTracking().FirstOrDefaultAsync(g => g.Name == name, cancellationToken);

    public async Task<IReadOnlyList<Grade>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await _db.Grades.AsNoTracking().OrderBy(g => g.Name).ToListAsync(cancellationToken);
}

public sealed class TeacherRepository : ITeacherRepository
{
    private readonly StudentProjectDbContext _db;
    public TeacherRepository(StudentProjectDbContext db) => _db = db;

    public Task<Teacher?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Teachers.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<Teacher?> GetByUsernameNormalizedAsync(string usernameNormalized, CancellationToken cancellationToken = default) =>
        _db.Teachers.FirstOrDefaultAsync(t => t.UsernameNormalized == usernameNormalized, cancellationToken);

    public async Task<(IReadOnlyList<Teacher>, int)> GetPagedAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _db.Teachers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(t => t.FullName.ToLower().Contains(term) || t.Username.ToLower().Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(t => t.CreatedAt)
            .Skip((Math.Max(page, 1) - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<bool> UsernameExistsAsync(string usernameNormalized, Guid? excludeTeacherId = null, CancellationToken cancellationToken = default) =>
        await _db.Teachers.AnyAsync(t => t.UsernameNormalized == usernameNormalized &&
            (excludeTeacherId == null || t.Id != excludeTeacherId), cancellationToken);

    public async Task AddAsync(Teacher teacher, CancellationToken cancellationToken = default)
    {
        _db.Teachers.Add(teacher);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Teacher teacher, CancellationToken cancellationToken = default)
    {
        _db.Update(teacher);
        await _db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class StudentRepository : IStudentRepository
{
    private readonly StudentProjectDbContext _db;
    public StudentRepository(StudentProjectDbContext db) => _db = db;

    public Task<Student?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Students.Include(s => s.Grade).FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<Student?> GetByUsernameNormalizedAsync(string usernameNormalized, CancellationToken cancellationToken = default) =>
        _db.Students.Include(s => s.Grade).FirstOrDefaultAsync(s => s.UsernameNormalized == usernameNormalized, cancellationToken);

    public async Task<(IReadOnlyList<Student>, int)> GetPagedByTeacherAsync(Guid teacherId, string? gradeName, string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _db.Students.AsNoTracking().Include(s => s.Grade).Where(s => s.TeacherId == teacherId);
        if (!string.IsNullOrWhiteSpace(gradeName))
            query = query.Where(s => s.Grade.Name == gradeName);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(s => s.FullName.ToLower().Contains(term) || s.Username.ToLower().Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(s => s.CreatedAt)
            .Skip((Math.Max(page, 1) - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<Student>> GetByTeacherAndGradeAsync(Guid teacherId, string gradeName, CancellationToken cancellationToken = default) =>
        await _db.Students.Include(s => s.Grade)
            .Where(s => s.TeacherId == teacherId && s.Grade.Name == gradeName)
            .ToListAsync(cancellationToken);

    public Task<bool> UsernameExistsAsync(string usernameNormalized, CancellationToken cancellationToken = default) =>
        _db.Students.AnyAsync(s => s.UsernameNormalized == usernameNormalized, cancellationToken);

    public async Task AddAsync(Student student, CancellationToken cancellationToken = default)
    {
        if (student.Grade is not null)
        {
            // Attach the already-tracked/existing grade instead of inserting a duplicate.
            _db.Attach(student.Grade);
            student.Grade = null!;
        }
        _db.Students.Add(student);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Student student, CancellationToken cancellationToken = default)
    {
        _db.Update(student);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateManyAsync(IReadOnlyList<Student> students, CancellationToken cancellationToken = default)
    {
        _db.Students.UpdateRange(students);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Student student, CancellationToken cancellationToken = default)
    {
        _db.Students.Remove(student);
        await _db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class VideoRepository : IVideoRepository
{
    private readonly StudentProjectDbContext _db;
    public VideoRepository(StudentProjectDbContext db) => _db = db;

    public Task<Video?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Videos.Include(v => v.Grade).FirstOrDefaultAsync(v => v.Id == id, cancellationToken);

    public async Task<(IReadOnlyList<Video>, int)> GetPagedByTeacherAsync(Guid teacherId, string? gradeName, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _db.Videos.AsNoTracking().Include(v => v.Grade).Where(v => v.TeacherId == teacherId);
        if (!string.IsNullOrWhiteSpace(gradeName))
            query = query.Where(v => v.Grade.Name == gradeName);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(v => v.CreatedAt)
            .Skip((Math.Max(page, 1) - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<Video>> GetByTeacherAndGradeAsync(Guid teacherId, Guid gradeId, CancellationToken cancellationToken = default) =>
        await _db.Videos.AsNoTracking().Include(v => v.Grade)
            .Where(v => v.TeacherId == teacherId && v.GradeId == gradeId)
            .OrderByDescending(v => v.CreatedAt).ToListAsync(cancellationToken);

    public async Task AddAsync(Video video, CancellationToken cancellationToken = default)
    {
        if (video.Grade is not null)
        {
            _db.Attach(video.Grade);
            video.Grade = null!;
        }
        _db.Videos.Add(video);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Video video, CancellationToken cancellationToken = default)
    {
        _db.Update(video);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Video video, CancellationToken cancellationToken = default)
    {
        _db.Videos.Remove(video);
        await _db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class AdminUserRepository : IAdminUserRepository
{
    private readonly StudentProjectDbContext _db;
    public AdminUserRepository(StudentProjectDbContext db) => _db = db;

    public Task<AdminUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Admins.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<AdminUser?> GetByUsernameNormalizedAsync(string usernameNormalized, CancellationToken cancellationToken = default) =>
        _db.Admins.FirstOrDefaultAsync(a => a.UsernameNormalized == usernameNormalized, cancellationToken);

    public Task<bool> AnyAsync(CancellationToken cancellationToken = default) => _db.Admins.AnyAsync(cancellationToken);

    public async Task AddAsync(AdminUser admin, CancellationToken cancellationToken = default)
    {
        _db.Admins.Add(admin);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(AdminUser admin, CancellationToken cancellationToken = default)
    {
        _db.Update(admin);
        await _db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class SessionRepository : ISessionRepository
{
    private readonly StudentProjectDbContext _db;
    public SessionRepository(StudentProjectDbContext db) => _db = db;

    public Task<Session?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        _db.Sessions.FirstOrDefaultAsync(s => s.TokenHash == tokenHash, cancellationToken);

    public Task<Session?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Sessions.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task AddAsync(Session session, CancellationToken cancellationToken = default)
    {
        _db.Sessions.Add(session);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Session session, CancellationToken cancellationToken = default)
    {
        _db.Update(session);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAllForUserAsync(UserRole role, Guid userId, Guid? exceptSessionId = null, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var sessions = await _db.Sessions
            .Where(s => s.UserRole == role && s.UserId == userId && s.RevokedAt == null &&
                        (exceptSessionId == null || s.Id != exceptSessionId))
            .ToListAsync(cancellationToken);
        foreach (var session in sessions)
            session.RevokedAt = now;
        if (sessions.Count > 0)
            await _db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class YouTubeChannelRepository : IYouTubeChannelRepository
{
    private readonly StudentProjectDbContext _db;
    public YouTubeChannelRepository(StudentProjectDbContext db) => _db = db;

    public Task<TeacherYouTubeChannel?> GetByTeacherIdAsync(Guid teacherId, CancellationToken cancellationToken = default) =>
        _db.YouTubeChannels.FirstOrDefaultAsync(c => c.TeacherId == teacherId, cancellationToken);

    public async Task UpsertAsync(TeacherYouTubeChannel channel, CancellationToken cancellationToken = default)
    {
        var existing = await GetByTeacherIdAsync(channel.TeacherId, cancellationToken);
        if (existing is null)
        {
            _db.YouTubeChannels.Add(channel);
        }
        else
        {
            existing.ChannelId = channel.ChannelId;
            existing.ChannelTitle = channel.ChannelTitle;
            existing.EncryptedRefreshToken = channel.EncryptedRefreshToken;
            existing.UpdatedAt = channel.UpdatedAt;
            _db.Update(existing);
        }
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteByTeacherIdAsync(Guid teacherId, CancellationToken cancellationToken = default)
    {
        var channel = await GetByTeacherIdAsync(teacherId, cancellationToken);
        if (channel is not null)
        {
            _db.YouTubeChannels.Remove(channel);
            await _db.SaveChangesAsync(cancellationToken);
        }
    }
}

public sealed class VideoUploadRepository : IVideoUploadRepository
{
    private readonly StudentProjectDbContext _db;
    public VideoUploadRepository(StudentProjectDbContext db) => _db = db;

    public Task<VideoUpload?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.VideoUploads.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public async Task<IReadOnlyList<VideoUpload>> GetByTeacherAsync(Guid teacherId, CancellationToken cancellationToken = default) =>
        await _db.VideoUploads.AsNoTracking().Where(u => u.TeacherId == teacherId)
            .OrderByDescending(u => u.InitiatedAt).ToListAsync(cancellationToken);

    public async Task<int> CountInitiatedOnAsync(DateTime utcDate, CancellationToken cancellationToken = default)
    {
        var day = DateTime.SpecifyKind(utcDate.Date, DateTimeKind.Utc);
        var nextDay = day.AddDays(1);
        return await _db.VideoUploads.CountAsync(u => u.InitiatedAt >= day && u.InitiatedAt < nextDay, cancellationToken);
    }

    public async Task AddAsync(VideoUpload upload, CancellationToken cancellationToken = default)
    {
        _db.VideoUploads.Add(upload);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(VideoUpload upload, CancellationToken cancellationToken = default)
    {
        _db.Update(upload);
        await _db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class YouTubeOAuthStateRepository : IYouTubeOAuthStateRepository
{
    private readonly StudentProjectDbContext _db;
    public YouTubeOAuthStateRepository(StudentProjectDbContext db) => _db = db;

    public Task<YouTubeOAuthState?> GetByStateHashAsync(string stateHash, CancellationToken cancellationToken = default) =>
        _db.YouTubeOAuthStates.FirstOrDefaultAsync(s => s.StateHash == stateHash, cancellationToken);

    public async Task AddAsync(YouTubeOAuthState state, CancellationToken cancellationToken = default)
    {
        _db.YouTubeOAuthStates.Add(state);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(YouTubeOAuthState state, CancellationToken cancellationToken = default)
    {
        _db.Update(state);
        await _db.SaveChangesAsync(cancellationToken);
    }
}
