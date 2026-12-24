using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace StudentProject.Api.Tests;

public sealed class ApiTestClient
{
    public HttpClient Http { get; }
    public string? CsrfToken { get; private set; }

    public ApiTestClient(HttpClient http) => Http = http;

    public async Task<JsonElement> LoginAsync(string username, string password)
    {
        var response = await Http.PostAsJsonAsync("/api/v1/auth/login", new { username, password });
        if (!response.IsSuccessStatusCode)
        {
            var errorText = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"Login failed for '{username}': {(int)response.StatusCode} {errorText}");
        }
        var body = await ReadDataAsync(response);
        CsrfToken = body.GetProperty("csrfToken").GetString();
        return body.GetProperty("user");
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null, bool includeCsrf = true)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (includeCsrf && CsrfToken is not null && method != HttpMethod.Get)
            request.Headers.Add("X-CSRF-TOKEN", CsrfToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return await Http.SendAsync(request);
    }

    public static async Task<JsonElement> ReadDataAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.GetProperty("data").Clone();
    }

    public static async Task<JsonElement> ReadEnvelopeAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }
}

public class AuthAndSecurityTests : IClassFixture<TestAppFactory>
{
    private readonly TestAppFactory _factory;
    public AuthAndSecurityTests(TestAppFactory factory) => _factory = factory;

    private ApiTestClient NewClient() => new(_factory.CreateApiClient());

    private async Task<ApiTestClient> AdminAsync()
    {
        var client = NewClient();
        await client.LoginAsync("rootadmin", "AdminPass123");
        return client;
    }

    private async Task<(ApiTestClient Admin, string TeacherId)> CreateTeacherAsync(string username)
    {
        var admin = await AdminAsync();
        var response = await admin.SendAsync(HttpMethod.Post, "/api/v1/admin/teachers",
            new { fullName = "Teacher " + username, username, password = "TeacherPass123" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var data = await ApiTestClient.ReadDataAsync(response);
        return (admin, data.GetProperty("id").GetString()!);
    }

    private async Task<ApiTestClient> TeacherAsync(string username)
    {
        var client = NewClient();
        await client.LoginAsync(username, "TeacherPass123");
        return client;
    }

    [Fact]
    public async Task UnauthenticatedRequest_Returns401Envelope()
    {
        var client = NewClient();
        var response = await client.Http.GetAsync("/api/v1/teacher/students");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var envelope = await ApiTestClient.ReadEnvelopeAsync(response);
        Assert.False(envelope.GetProperty("success").GetBoolean());
        Assert.Equal("UNAUTHORIZED", envelope.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        var client = NewClient();
        var response = await client.Http.PostAsJsonAsync("/api/v1/auth/login", new { username = "rootadmin", password = "nope-nope" });
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"Expected 401, got {(int)response.StatusCode}: {body}");
    }

    [Fact]
    public async Task SecondAdmin_CannotBeCreatedWithAdminUsername()
    {
        var admin = await AdminAsync();
        var response = await admin.SendAsync(HttpMethod.Post, "/api/v1/admin/teachers",
            new { fullName = "Fake", username = "rootadmin", password = "Password123" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var envelope = await ApiTestClient.ReadEnvelopeAsync(response);
        Assert.Equal("USERNAME_TAKEN", envelope.GetProperty("code").GetString());
    }

    [Fact]
    public async Task MutatingRequest_WithoutCsrf_IsRejected_WithCsrf_Succeeds()
    {
        await CreateTeacherAsync("csrfTeacher");
        var teacher = await TeacherAsync("csrfTeacher");

        var noCsrf = await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/students",
            new { fullName = "Kid", username = "csrfkid", password = "StudentPass123", grade = "Primary1" }, includeCsrf: false);
        Assert.Equal(HttpStatusCode.Forbidden, noCsrf.StatusCode);
        var envelope = await ApiTestClient.ReadEnvelopeAsync(noCsrf);
        Assert.Equal("CSRF_VALIDATION_FAILED", envelope.GetProperty("code").GetString());

        var withCsrf = await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/students",
            new { fullName = "Kid", username = "csrfkid", password = "StudentPass123", grade = "Primary1" });
        Assert.Equal(HttpStatusCode.Created, withCsrf.StatusCode);
    }

    [Fact]
    public async Task Teacher_CannotTouchAnotherTeachersStudent()
    {
        await CreateTeacherAsync("ownerTeacher");
        await CreateTeacherAsync("otherTeacher");
        var owner = await TeacherAsync("ownerTeacher");
        var created = await owner.SendAsync(HttpMethod.Post, "/api/v1/teacher/students",
            new { fullName = "Kid", username = "ownedkid", password = "StudentPass123", grade = "Prep1" });
        var student = await ApiTestClient.ReadDataAsync(created);
        var studentId = student.GetProperty("id").GetString();

        var other = await TeacherAsync("otherTeacher");
        var put = await other.SendAsync(HttpMethod.Put, $"/api/v1/teacher/students/{studentId}",
            new { fullName = "Hacked", grade = "Prep2" });
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);

        var delete = await other.SendAsync(HttpMethod.Delete, $"/api/v1/teacher/students/{studentId}", new { confirm = true });
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);

        var list = await other.SendAsync(HttpMethod.Get, "/api/v1/teacher/students?search=ownedkid");
        var data = await ApiTestClient.ReadDataAsync(list);
        Assert.Equal(0, data.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task SuspendedStudent_IsKickedImmediately()
    {
        await CreateTeacherAsync("suspendTeacher");
        var teacher = await TeacherAsync("suspendTeacher");
        var created = await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/students",
            new { fullName = "Kid", username = "suspendkid", password = "StudentPass123", grade = "Primary2" });
        var student = await ApiTestClient.ReadDataAsync(created);
        var studentId = student.GetProperty("id").GetString();

        var pupil = NewClient();
        await pupil.LoginAsync("suspendkid", "StudentPass123");
        Assert.Equal(HttpStatusCode.OK, (await pupil.Http.GetAsync("/api/v1/auth/me")).StatusCode);

        var patch = await teacher.SendAsync(HttpMethod.Patch, $"/api/v1/teacher/students/{studentId}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await pupil.Http.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task LoginFromSecondDevice_KillsFirstSession()
    {
        await CreateTeacherAsync("deviceTeacher");
        var teacher = await TeacherAsync("deviceTeacher");
        await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/students",
            new { fullName = "Kid", username = "devicekid", password = "StudentPass123", grade = "Primary3" });

        var firstDevice = NewClient();
        await firstDevice.LoginAsync("devicekid", "StudentPass123");
        Assert.Equal(HttpStatusCode.OK, (await firstDevice.Http.GetAsync("/api/v1/auth/me")).StatusCode);

        var secondDevice = NewClient();
        await secondDevice.LoginAsync("devicekid", "StudentPass123");

        Assert.Equal(HttpStatusCode.Unauthorized, (await firstDevice.Http.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await secondDevice.Http.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Student_CannotSeeOtherGradeVideo()
    {
        await CreateTeacherAsync("videoTeacher");
        var teacher = await TeacherAsync("videoTeacher");
        await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/students",
            new { fullName = "Kid", username = "videokid", password = "StudentPass123", grade = "Primary1" });

        var ownResp = await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/videos",
            new { title = "Own", youtubeUrl = "https://youtu.be/AAAAAAAAAAA", grade = "Primary1" });
        var own = await ApiTestClient.ReadDataAsync(ownResp);
        var otherResp = await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/videos",
            new { title = "Other", youtubeUrl = "https://youtu.be/BBBBBBBBBBB", grade = "Prep1" });
        var other = await ApiTestClient.ReadDataAsync(otherResp);

        var pupil = NewClient();
        await pupil.LoginAsync("videokid", "StudentPass123");

        var listResp = await pupil.Http.GetAsync("/api/v1/student/videos");
        var list = await ApiTestClient.ReadDataAsync(listResp);
        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal(own.GetProperty("id").GetString(), list[0].GetProperty("id").GetString());

        var forbidden = await pupil.Http.GetAsync($"/api/v1/student/videos/{other.GetProperty("id").GetString()}");
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
    }

    [Fact]
    public async Task Account_LocksAfterFiveFailedLogins()
    {
        await CreateTeacherAsync("lockTeacher");
        var teacher = await TeacherAsync("lockTeacher");
        await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/students",
            new { fullName = "Kid", username = "lockkid", password = "StudentPass123", grade = "Primary4" });

        var attacker = NewClient();
        for (var i = 0; i < 5; i++)
        {
            var fail = await attacker.Http.PostAsJsonAsync("/api/v1/auth/login", new { username = "lockkid", password = "wrong-password" });
            Assert.Equal(HttpStatusCode.Unauthorized, fail.StatusCode);
        }

        var locked = await NewClient().Http.PostAsJsonAsync("/api/v1/auth/login", new { username = "lockkid", password = "StudentPass123" });
        Assert.Equal(HttpStatusCode.Locked, locked.StatusCode);
    }

    [Fact]
    public async Task InvalidGrade_ReturnsValidationEnvelope()
    {
        await CreateTeacherAsync("validTeacher");
        var teacher = await TeacherAsync("validTeacher");
        var response = await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/students",
            new { fullName = "Kid", username = "validkid", password = "StudentPass123", grade = "College9" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var envelope = await ApiTestClient.ReadEnvelopeAsync(response);
        Assert.Equal("VALIDATION_ERROR", envelope.GetProperty("code").GetString());
        Assert.True(envelope.GetProperty("errors").TryGetProperty("grade", out _));
    }

    [Fact]
    public async Task Student_CannotCallTeacherEndpoints()
    {
        await CreateTeacherAsync("roleTeacher");
        var teacher = await TeacherAsync("roleTeacher");
        await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/students",
            new { fullName = "Kid", username = "rolekid", password = "StudentPass123", grade = "Primary1" });

        var pupil = NewClient();
        await pupil.LoginAsync("rolekid", "StudentPass123");
        var response = await pupil.Http.GetAsync("/api/v1/teacher/students");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesSession()
    {
        await CreateTeacherAsync("logoutTeacher");
        var teacher = await TeacherAsync("logoutTeacher");
        var logout = await teacher.SendAsync(HttpMethod.Post, "/api/v1/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await teacher.Http.GetAsync("/api/v1/auth/me")).StatusCode);
    }
}

public class YouTubeApiTests : IClassFixture<TestAppFactory>
{
    private readonly TestAppFactory _factory;
    public YouTubeApiTests(TestAppFactory factory) => _factory = factory;

    private ApiTestClient NewClient() => new(_factory.CreateApiClient());

    private async Task<ApiTestClient> SetupTeacherWithStudentAsync(string suffix)
    {
        var admin = NewClient();
        await admin.LoginAsync("rootadmin", "AdminPass123");
        await admin.SendAsync(HttpMethod.Post, "/api/v1/admin/teachers",
            new { fullName = "YT Teacher", username = "yt" + suffix, password = "TeacherPass123" });

        var teacher = NewClient();
        await teacher.LoginAsync("yt" + suffix, "TeacherPass123");
        await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/students",
            new { fullName = "Kid", username = "ytkid" + suffix, password = "StudentPass123", grade = "Primary1" });
        return teacher;
    }

    private async Task<string> ConnectAsync(ApiTestClient teacher)
    {
        var connectResp = await teacher.Http.GetAsync("/api/v1/teacher/youtube/connect");
        Assert.Equal(HttpStatusCode.OK, connectResp.StatusCode);
        var connectData = await ApiTestClient.ReadDataAsync(connectResp);
        var url = connectData.GetProperty("authorizationUrl").GetString()!;
        Assert.Contains("fake-google.test", url);
        var state = url.Split("state=")[1].Split('&')[0];

        var callbackResp = await teacher.Http.GetAsync($"/api/v1/teacher/youtube/callback?code=code-1&state={Uri.EscapeDataString(state)}");
        Assert.Equal(HttpStatusCode.OK, callbackResp.StatusCode);
        var status = await ApiTestClient.ReadDataAsync(callbackResp);
        Assert.True(status.GetProperty("connected").GetBoolean());
        return state;
    }

    [Fact]
    public async Task UploadFlow_EndToEnd_StudentSeesCompletedVideo()
    {
        var teacher = await SetupTeacherWithStudentAsync("flow");
        await ConnectAsync(teacher);

        var initiateResp = await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/youtube/uploads/initiate",
            new { title = "Lesson 1", grade = "Primary1", contentType = "video/mp4", fileSizeBytes = 1024, madeForKids = false });
        Assert.Equal(HttpStatusCode.Created, initiateResp.StatusCode);
        var initiated = await ApiTestClient.ReadDataAsync(initiateResp);
        var uploadId = initiated.GetProperty("uploadId").GetString();
        Assert.Contains("upload.fake.test", initiated.GetProperty("uploadUrl").GetString());

        var completeResp = await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/youtube/uploads/complete",
            new { uploadId, youtubeVideoId = "goodVideo11" });
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);
        var video = await ApiTestClient.ReadDataAsync(completeResp);
        Assert.Equal("goodVideo11", video.GetProperty("youtubeVideoId").GetString());

        var pupil = NewClient();
        await pupil.LoginAsync("ytkidflow", "StudentPass123");
        var list = await ApiTestClient.ReadDataAsync(await pupil.Http.GetAsync("/api/v1/student/videos"));
        Assert.Equal(1, list.GetArrayLength());
    }

    [Fact]
    public async Task Complete_WithForeignChannelVideo_IsRejected()
    {
        var teacher = await SetupTeacherWithStudentAsync("foreign");
        await ConnectAsync(teacher);

        var initiateResp = await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/youtube/uploads/initiate",
            new { title = "Lesson", grade = "Primary1", contentType = "video/mp4", fileSizeBytes = 1024, madeForKids = false });
        var initiated = await ApiTestClient.ReadDataAsync(initiateResp);

        var completeResp = await teacher.SendAsync(HttpMethod.Post, "/api/v1/teacher/youtube/uploads/complete",
            new { uploadId = initiated.GetProperty("uploadId").GetString(), youtubeVideoId = "otherChannelVideo" });
        Assert.Equal(HttpStatusCode.Forbidden, completeResp.StatusCode);
    }

    [Fact]
    public async Task Status_BeforeConnect_ReportsNotConnected()
    {
        var teacher = await SetupTeacherWithStudentAsync("lonely");
        var response = await teacher.Http.GetAsync("/api/v1/teacher/youtube/status");
        var status = await ApiTestClient.ReadDataAsync(response);
        Assert.False(status.GetProperty("connected").GetBoolean());
    }
}
