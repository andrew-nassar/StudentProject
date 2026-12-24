using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Application.DTOs;
using StudentProject.Domain.Entities;
using StudentProject.Infrastructure.Persistence;
using StudentProject.Infrastructure.Security;

namespace StudentProject.Application.Tests;

public sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _now;
    public FakeTimeProvider(DateTimeOffset now) => _now = now;
    public void Advance(TimeSpan by) => _now = _now.Add(by);
    public override DateTimeOffset GetUtcNow() => _now;
}

public sealed class FakeYouTubeService : IYouTubeService
{
    public const string ChannelId = "UC-teacher-channel";
    public bool IsConfigured => true;

    public string BuildAuthorizationUrl(string state) => $"https://fake-google.test/auth?state={state}";

    public Task<YouTubeTokenExchangeResult> ExchangeCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        if (code == "revoked-code") throw StudentProject.Application.Common.Exceptions.YouTubeApiException.ReauthRequired();
        return Task.FromResult(new YouTubeTokenExchangeResult("refresh-token-123", "access-123"));
    }

    public Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken cancellationToken = default) =>
        Task.FromResult("access-123");

    public Task<YouTubeChannelInfo> GetConnectedChannelAsync(string accessToken, CancellationToken cancellationToken = default) =>
        Task.FromResult(new YouTubeChannelInfo(ChannelId, "قناة المدرس"));

    public Task<YouTubeUploadInitiation> InitiateResumableUploadAsync(string accessToken, YouTubeUploadRequest request, string? origin, CancellationToken cancellationToken = default) =>
        Task.FromResult(new YouTubeUploadInitiation("https://upload.fake.test/session/abc"));

    public Task<YouTubeVideoInfo?> GetVideoAsync(string accessToken, string videoId, CancellationToken cancellationToken = default)
    {
        var info = videoId switch
        {
            "otherChannelVideo" => new YouTubeVideoInfo(videoId, "UC-other", "x", "unlisted", "processed"),
            "privateVideo" => new YouTubeVideoInfo(videoId, ChannelId, "x", "private", "processed"),
            _ => new YouTubeVideoInfo(videoId, ChannelId, "x", "unlisted", "processed")
        };
        return Task.FromResult<YouTubeVideoInfo?>(info);
    }

    public Task RevokeTokenAsync(string token, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public sealed class TestDb : IDisposable
{
    public StudentProjectDbContext Db { get; }
    private readonly SqliteConnection _connection;
    public PasswordHasher Hasher { get; } = new(1_000);
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero));

    public GradeRepository Grades { get; }
    public TeacherRepository Teachers { get; }
    public StudentRepository Students { get; }
    public VideoRepository Videos { get; }
    public AdminUserRepository Admins { get; }
    public SessionRepository Sessions { get; }
    public YouTubeChannelRepository Channels { get; }
    public VideoUploadRepository Uploads { get; }
    public YouTubeOAuthStateRepository OAuthStates { get; }
    public SessionService SessionService { get; }
    public SecretProtector Protector { get; } = new(new byte[32].Select((_, i) => (byte)i).ToArray());

    public TestDb()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<StudentProjectDbContext>()
            .UseSqlite(_connection)
            .Options;
        Db = new StudentProjectDbContext(options);
        Db.Database.EnsureCreated();

        Grades = new GradeRepository(Db);
        Teachers = new TeacherRepository(Db);
        Students = new StudentRepository(Db);
        Videos = new VideoRepository(Db);
        Admins = new AdminUserRepository(Db);
        Sessions = new SessionRepository(Db);
        Channels = new YouTubeChannelRepository(Db);
        Uploads = new VideoUploadRepository(Db);
        OAuthStates = new YouTubeOAuthStateRepository(Db);
        SessionService = new SessionService(Sessions, Admins, Teachers, Students, Clock);
    }

    public async Task SeedGradesAsync() =>
        await new DbInitializer(Db, Hasher, NullLogger<DbInitializer>.Instance).InitializeAsync(null, null, null);

    public async Task<Teacher> AddTeacherAsync(string username = "teacher1")
    {
        var teacher = new Teacher
        {
            Id = Guid.NewGuid(),
            FullName = "Teacher " + username,
            Username = username,
            UsernameNormalized = username.ToUpperInvariant(),
            PasswordHash = Hasher.Hash("TeacherPass123"),
            IsActive = true,
            CreatedAt = Clock.GetUtcNow().UtcDateTime
        };
        await Teachers.AddAsync(teacher);
        return teacher;
    }

    public async Task<Student> AddStudentAsync(Guid teacherId, string username, string gradeName, string password = "StudentPass123")
    {
        var grade = await Grades.GetByNameAsync(gradeName);
        var student = new Student
        {
            Id = Guid.NewGuid(),
            FullName = "Student " + username,
            Username = username,
            UsernameNormalized = username.ToUpperInvariant(),
            PasswordHash = Hasher.Hash(password),
            TeacherId = teacherId,
            GradeId = grade!.Id,
            Grade = grade,
            IsActive = true,
            CreatedAt = Clock.GetUtcNow().UtcDateTime
        };
        await Students.AddAsync(student);
        return student;
    }

    public async Task<Grade> GradeAsync(string name) => (await Grades.GetByNameAsync(name))!;

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}
