using Microsoft.Extensions.Options;
using StudentProject.Application.Auth;
using StudentProject.Application.Admin;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Application.Common.Models;
using StudentProject.Application.StudentVideos;
using StudentProject.Application.TeacherStudents;
using StudentProject.Application.TeacherVideos;
using StudentProject.Application.YouTube;
using StudentProject.Domain.Entities;
using Xunit;

namespace StudentProject.Application.Tests;

public class TeacherStudentIsolationTests : IDisposable
{
    private readonly TestDb _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Teacher_CannotReadUpdateOrDeleteAnotherTeachersStudent()
    {
        await _db.SeedGradesAsync();
        var teacherA = await _db.AddTeacherAsync("teacherA");
        var teacherB = await _db.AddTeacherAsync("teacherB");
        var studentA = await _db.AddStudentAsync(teacherA.Id, "studentA", "Primary1");

        var list = await new GetTeacherStudentsQueryHandler(_db.Students)
            .Handle(new GetTeacherStudentsQuery(teacherB.Id, null, null, 1, 20), CancellationToken.None);
        Assert.Empty(list.Items);

        await Assert.ThrowsAsync<NotFoundException>(() => new UpdateStudentCommandHandler(_db.Students, _db.Grades)
            .Handle(new UpdateStudentCommand(teacherB.Id, studentA.Id, "Hacked", "Prep1"), CancellationToken.None));

        await Assert.ThrowsAsync<NotFoundException>(() => new DeleteStudentCommandHandler(_db.Students, _db.SessionService)
            .Handle(new DeleteStudentCommand(teacherB.Id, studentA.Id, true), CancellationToken.None));

        await Assert.ThrowsAsync<NotFoundException>(() => new SetStudentStatusCommandHandler(_db.Students, _db.SessionService)
            .Handle(new SetStudentStatusCommand(teacherB.Id, studentA.Id, false), CancellationToken.None));

        var untouched = await _db.Students.GetByIdAsync(studentA.Id);
        Assert.NotNull(untouched);
        Assert.Equal("Student studentA", untouched!.FullName);
        Assert.True(untouched.IsActive);
    }

    [Fact]
    public async Task CreateStudent_UsernameMustBeUniqueSystemWide()
    {
        await _db.SeedGradesAsync();
        var teacherA = await _db.AddTeacherAsync("teacherA");
        var teacherB = await _db.AddTeacherAsync("teacherB");
        await _db.AddStudentAsync(teacherA.Id, "sharedname", "Primary1");

        var createB = new CreateStudentCommandHandler(_db.Students, _db.Teachers, _db.Admins, _db.Grades, _db.Hasher, _db.Clock);
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            createB.Handle(new CreateStudentCommand(teacherB.Id, "Other", "SharedName", "Password123", "Primary2"), CancellationToken.None));
        Assert.Equal("USERNAME_TAKEN", ex.Code);

        // Colliding with a teacher username is also rejected.
        await Assert.ThrowsAsync<ConflictException>(() =>
            createB.Handle(new CreateStudentCommand(teacherB.Id, "Other", "teacherA", "Password123", "Primary2"), CancellationToken.None));
    }

    [Fact]
    public async Task PromoteGrade_MovesOnlyOwnStudents()
    {
        await _db.SeedGradesAsync();
        var teacherA = await _db.AddTeacherAsync("teacherA");
        var teacherB = await _db.AddTeacherAsync("teacherB");
        await _db.AddStudentAsync(teacherA.Id, "a1", "Primary1");
        await _db.AddStudentAsync(teacherA.Id, "a2", "Primary1");
        var otherTeachersStudent = await _db.AddStudentAsync(teacherB.Id, "b1", "Primary1");

        var result = await new PromoteGradeCommandHandler(_db.Students, _db.Grades)
            .Handle(new PromoteGradeCommand(teacherA.Id, "Primary1", "Primary2"), CancellationToken.None);

        Assert.Equal(2, result.MovedCount);
        var moved = await _db.Students.GetByTeacherAndGradeAsync(teacherA.Id, "Primary2");
        Assert.Equal(2, moved.Count);
        var untouched = await _db.Students.GetByIdAsync(otherTeachersStudent.Id);
        Assert.Equal("Primary1", untouched!.Grade.Name);
    }

    [Fact]
    public async Task DeactivateGrade_DeactivatesOwnStudentsAndRevokesTheirSessions()
    {
        await _db.SeedGradesAsync();
        var teacherA = await _db.AddTeacherAsync("teacherA");
        var s1 = await _db.AddStudentAsync(teacherA.Id, "s1", "Prep1");
        await _db.AddStudentAsync(teacherA.Id, "s2", "Prep1");
        var session = await _db.SessionService.CreateAsync(UserRole.Student, s1.Id, teacherA.Id);
        Assert.NotNull(await _db.SessionService.ValidateAsync(session.Token));

        var result = await new DeactivateGradeCommandHandler(_db.Students, _db.SessionService)
            .Handle(new DeactivateGradeCommand(teacherA.Id, "Prep1", true), CancellationToken.None);

        Assert.Equal(2, result.StudentsDeactivated);
        Assert.Null(await _db.SessionService.ValidateAsync(session.Token));
    }

    [Fact]
    public async Task SuspendedStudent_IsKickedImmediately()
    {
        await _db.SeedGradesAsync();
        var teacherA = await _db.AddTeacherAsync("teacherA");
        var student = await _db.AddStudentAsync(teacherA.Id, "suspended", "Primary3");
        var session = await _db.SessionService.CreateAsync(UserRole.Student, student.Id, teacherA.Id);
        Assert.NotNull(await _db.SessionService.ValidateAsync(session.Token));

        await new SetStudentStatusCommandHandler(_db.Students, _db.SessionService)
            .Handle(new SetStudentStatusCommand(teacherA.Id, student.Id, false), CancellationToken.None);

        Assert.Null(await _db.SessionService.ValidateAsync(session.Token));
    }

    [Fact]
    public async Task SecondLogin_RevokesFirstSession()
    {
        await _db.SeedGradesAsync();
        var teacher = await _db.AddTeacherAsync("teacherA");
        var student = await _db.AddStudentAsync(teacher.Id, "deviceStudent", "Primary4", "StudentPass123");

        var login = new LoginCommandHandler(_db.Admins, _db.Teachers, _db.Students, _db.Hasher, _db.SessionService, _db.Clock);
        var first = await login.Handle(new LoginCommand("deviceStudent", "StudentPass123"), CancellationToken.None);
        var second = await login.Handle(new LoginCommand("deviceStudent", "StudentPass123"), CancellationToken.None);

        Assert.Null(await _db.SessionService.ValidateAsync(first.SessionToken));
        Assert.NotNull(await _db.SessionService.ValidateAsync(second.SessionToken));
        _ = student;
    }

    [Fact]
    public async Task Login_LocksAccountAfterFiveFailures_ThenUnlocksAfterWindow()
    {
        await _db.SeedGradesAsync();
        var teacher = await _db.AddTeacherAsync("teacherA");
        await _db.AddStudentAsync(teacher.Id, "lockme", "Primary5", "StudentPass123");
        var login = new LoginCommandHandler(_db.Admins, _db.Teachers, _db.Students, _db.Hasher, _db.SessionService, _db.Clock);

        for (var i = 0; i < 5; i++)
        {
            await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
                login.Handle(new LoginCommand("lockme", "wrong-password"), CancellationToken.None));
        }

        // Even the correct password is refused while locked.
        await Assert.ThrowsAsync<AccountLockedException>(() =>
            login.Handle(new LoginCommand("lockme", "StudentPass123"), CancellationToken.None));

        _db.Clock.Advance(TimeSpan.FromMinutes(16));
        var ok = await login.Handle(new LoginCommand("lockme", "StudentPass123"), CancellationToken.None);
        Assert.Equal("lockme", ok.User.Username);
    }
}

public class VideoIsolationTests : IDisposable
{
    private readonly TestDb _db = new();
    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task ManualVideo_Crud_IsTeacherScoped_AndParsesYoutubeIds()
    {
        await _db.SeedGradesAsync();
        var teacherA = await _db.AddTeacherAsync("teacherA");
        var teacherB = await _db.AddTeacherAsync("teacherB");

        var create = new CreateVideoCommandHandler(_db.Videos, _db.Grades, _db.Clock);
        var video = await create.Handle(
            new CreateVideoCommand(teacherA.Id, "درس الرياضيات", "https://youtu.be/dQw4w9WgXcQ", "Primary1"), CancellationToken.None);

        Assert.Equal("dQw4w9WgXcQ", video.YouTubeVideoId);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", video.YouTubeUrl);
        Assert.Contains("dQw4w9WgXcQ", video.EmbedUrl);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            new UpdateVideoCommandHandler(_db.Videos, _db.Grades)
                .Handle(new UpdateVideoCommand(teacherB.Id, video.Id, "x", "https://youtu.be/dQw4w9WgXcQ", "Prep1"), CancellationToken.None));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            new DeleteVideoCommandHandler(_db.Videos)
                .Handle(new DeleteVideoCommand(teacherB.Id, video.Id), CancellationToken.None));

        var bList = await new GetTeacherVideosQueryHandler(_db.Videos)
            .Handle(new GetTeacherVideosQuery(teacherB.Id, null, 1, 20), CancellationToken.None);
        Assert.Empty(bList.Items);
    }

    [Fact]
    public async Task Student_SeesOnlyOwnTeachersVideosForOwnGrade()
    {
        await _db.SeedGradesAsync();
        var teacherA = await _db.AddTeacherAsync("teacherA");
        var teacherB = await _db.AddTeacherAsync("teacherB");
        var create = new CreateVideoCommandHandler(_db.Videos, _db.Grades, _db.Clock);

        var own = await create.Handle(new CreateVideoCommand(teacherA.Id, "Own", "https://youtu.be/AAAAAAAAAAA", "Primary1"), CancellationToken.None);
        var otherGrade = await create.Handle(new CreateVideoCommand(teacherA.Id, "OtherGrade", "https://youtu.be/BBBBBBBBBBB", "Prep1"), CancellationToken.None);
        var otherTeacher = await create.Handle(new CreateVideoCommand(teacherB.Id, "OtherTeacher", "https://youtu.be/CCCCCCCCCCC", "Primary1"), CancellationToken.None);

        var grade1 = await _db.GradeAsync("Primary1");
        var list = await new GetStudentVideosQueryHandler(_db.Videos)
            .Handle(new GetStudentVideosQuery(teacherA.Id, grade1.Id), CancellationToken.None);
        Assert.Single(list);
        Assert.Equal(own.Id, list[0].Id);

        var getById = new GetStudentVideoByIdQueryHandler(_db.Videos);
        Assert.Equal(own.Id, (await getById.Handle(new GetStudentVideoByIdQuery(teacherA.Id, grade1.Id, own.Id), CancellationToken.None)).Id);
        await Assert.ThrowsAsync<NotFoundException>(() =>
            getById.Handle(new GetStudentVideoByIdQuery(teacherA.Id, grade1.Id, otherGrade.Id), CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            getById.Handle(new GetStudentVideoByIdQuery(teacherA.Id, grade1.Id, otherTeacher.Id), CancellationToken.None));
    }
}

public class YouTubeFlowTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly FakeYouTubeService _youTube = new();

    public void Dispose() => _db.Dispose();

    private async Task<Teacher> ConnectTeacherAsync(string username = "teacherA")
    {
        await _db.SeedGradesAsync();
        var teacher = await _db.AddTeacherAsync(username);

        var session = await _db.SessionService.CreateAsync(UserRole.Teacher, teacher.Id, teacher.Id);
        var connect = new ConnectYouTubeQueryHandler(_youTube, _db.OAuthStates, _db.Clock);
        var connected = await connect.Handle(new ConnectYouTubeQuery(teacher.Id, session.SessionId, null), CancellationToken.None);
        var state = connected.AuthorizationUrl.Split("state=")[1];

        var callback = new HandleYouTubeCallbackCommandHandler(_youTube, _db.OAuthStates, _db.Channels, _db.Protector, _db.Clock);
        var (status, _) = await callback.Handle(new HandleYouTubeCallbackCommand("code-1", state, teacher.Id, session.SessionId), CancellationToken.None);
        Assert.True(status.Connected);
        Assert.Equal(FakeYouTubeService.ChannelId, status.ChannelId);
        return teacher;
    }

    private InitiateYouTubeUploadCommandHandler MakeInitiate(int quota = 100) =>
        new(_youTube, _db.Channels, _db.Uploads, _db.Protector,
            Options.Create(new YouTubeOptions { DailyUploadQuota = quota }), _db.Clock);

    [Fact]
    public async Task Initiate_WithoutLinkedChannel_IsRejected()
    {
        await _db.SeedGradesAsync();
        var teacher = await _db.AddTeacherAsync("lonely");
        var ex = await Assert.ThrowsAsync<YouTubeApiException>(() =>
            MakeInitiate().Handle(new InitiateYouTubeUploadCommand(teacher.Id, "Title", "Primary1", "video/mp4", 1000, false, null), CancellationToken.None));
        Assert.Equal("YOUTUBE_NOT_CONNECTED", ex.Code);
    }

    [Fact]
    public async Task Complete_HappyPath_CreatesUnlistedVideoForTheGrade()
    {
        var teacher = await ConnectTeacherAsync();
        var initiated = await MakeInitiate().Handle(
            new InitiateYouTubeUploadCommand(teacher.Id, "درس جديد", "Primary2", "video/mp4", 2048, false, "http://localhost:5173"), CancellationToken.None);
        Assert.NotEmpty(initiated.UploadUrl);

        var complete = new CompleteYouTubeUploadCommandHandler(_youTube, _db.Channels, _db.Uploads, _db.Videos, _db.Grades, _db.Protector, _db.Clock);
        var video = await complete.Handle(new CompleteYouTubeUploadCommand(teacher.Id, initiated.UploadId, "goodVideo11"), CancellationToken.None);

        Assert.Equal("Primary2", video.Grade);
        Assert.Equal("goodVideo11", video.YouTubeVideoId);
        var grade2 = await _db.GradeAsync("Primary2");
        var studentView = await new GetStudentVideosQueryHandler(_db.Videos)
            .Handle(new GetStudentVideosQuery(teacher.Id, grade2.Id), CancellationToken.None);
        Assert.Single(studentView);
    }

    [Fact]
    public async Task Complete_VideoFromAnotherChannel_IsRejectedAndNothingIsPublished()
    {
        var teacher = await ConnectTeacherAsync();
        var initiated = await MakeInitiate().Handle(
            new InitiateYouTubeUploadCommand(teacher.Id, "t", "Primary1", "video/mp4", 10, false, null), CancellationToken.None);

        var complete = new CompleteYouTubeUploadCommandHandler(_youTube, _db.Channels, _db.Uploads, _db.Videos, _db.Grades, _db.Protector, _db.Clock);
        await Assert.ThrowsAsync<ForbiddenAppException>(() =>
            complete.Handle(new CompleteYouTubeUploadCommand(teacher.Id, initiated.UploadId, "otherChannelVideo"), CancellationToken.None));

        var grade1 = await _db.GradeAsync("Primary1");
        var studentView = await new GetStudentVideosQueryHandler(_db.Videos)
            .Handle(new GetStudentVideosQuery(teacher.Id, grade1.Id), CancellationToken.None);
        Assert.Empty(studentView);
    }

    [Fact]
    public async Task Complete_PrivateVideo_IsRejected()
    {
        var teacher = await ConnectTeacherAsync();
        var initiated = await MakeInitiate().Handle(
            new InitiateYouTubeUploadCommand(teacher.Id, "t", "Primary1", "video/mp4", 10, false, null), CancellationToken.None);

        var complete = new CompleteYouTubeUploadCommandHandler(_youTube, _db.Channels, _db.Uploads, _db.Videos, _db.Grades, _db.Protector, _db.Clock);
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            complete.Handle(new CompleteYouTubeUploadCommand(teacher.Id, initiated.UploadId, "privateVideo"), CancellationToken.None));
        Assert.Equal("VIDEO_NOT_UNLISTED", ex.Code);
    }

    [Fact]
    public async Task Initiate_WhenProjectQuotaReached_ReturnsQuotaExceeded()
    {
        var teacher = await ConnectTeacherAsync();
        var initiated = await MakeInitiate(quota: 1).Handle(
            new InitiateYouTubeUploadCommand(teacher.Id, "t", "Primary1", "video/mp4", 10, false, null), CancellationToken.None);
        Assert.NotNull(initiated);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(() =>
            MakeInitiate(quota: 1).Handle(new InitiateYouTubeUploadCommand(teacher.Id, "t2", "Primary1", "video/mp4", 10, false, null), CancellationToken.None));
        Assert.Equal("QUOTA_EXCEEDED", ex.Code);
        Assert.Equal(429, ex.StatusCode);
    }

    [Fact]
    public async Task Callback_WithUnknownState_IsRejected()
    {
        await _db.SeedGradesAsync();
        var teacher = await _db.AddTeacherAsync("teacherA");
        var session = await _db.SessionService.CreateAsync(UserRole.Teacher, teacher.Id, teacher.Id);
        var callback = new HandleYouTubeCallbackCommandHandler(_youTube, _db.OAuthStates, _db.Channels, _db.Protector, _db.Clock);
        await Assert.ThrowsAsync<ForbiddenAppException>(() =>
            callback.Handle(new HandleYouTubeCallbackCommand("code", "bogus-state", teacher.Id, session.SessionId), CancellationToken.None));
    }
}

public class YouTubeUrlParserTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?si=xyz", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://example.com/video", null)]
    public void TryGetVideoId_Cases(string url, string? expected) =>
        Assert.Equal(expected, YouTubeUrlParser.TryGetVideoId(url));
}
