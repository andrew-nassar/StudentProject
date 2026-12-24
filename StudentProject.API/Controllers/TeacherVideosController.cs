using System.Text.Json.Serialization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using StudentProject.API.Common;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.DTOs;
using StudentProject.Application.TeacherVideos;
using StudentProject.Application.YouTube;

namespace StudentProject.API.Controllers;

public sealed record CreateVideoRequest(string Title, [property: JsonPropertyName("youtubeUrl")] string YouTubeUrl, string Grade);
public sealed record InitiateUploadRequest(string Title, string Grade, string ContentType, long FileSizeBytes, bool MadeForKids);
public sealed record CompleteUploadRequest(Guid UploadId, [property: JsonPropertyName("youtubeVideoId")] string YouTubeVideoId);

[Route("api/v1/teacher")]
[Authorize(Roles = "Teacher")]
public sealed class TeacherVideosController : ApiControllerBase
{
    private readonly IMediator _mediator;
    private readonly IOptions<AuthCookieOptions> _options;

    public TeacherVideosController(IMediator mediator, IOptions<AuthCookieOptions> options)
    {
        _mediator = mediator;
        _options = options;
    }

    private ApiCurrentUser Current => CurrentUserAccessor.Get(HttpContext);
    private Guid TeacherId => Current.TeacherId ?? throw new InvalidOperationException("Teacher claim missing.");

    [HttpGet("videos")]
    public async Task<IActionResult> ListVideos([FromQuery] string? grade, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await _mediator.Send(new GetTeacherVideosQuery(TeacherId, grade, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100)), cancellationToken);
        return Success(result);
    }

    [HttpPost("videos")]
    [ProducesResponseType(typeof(ApiResponse<VideoDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateVideo([FromBody] CreateVideoRequest request, CancellationToken cancellationToken)
    {
        var video = await _mediator.Send(new CreateVideoCommand(TeacherId, request.Title, request.YouTubeUrl, request.Grade), cancellationToken);
        return Created($"/api/v1/teacher/videos/{video.Id}", video, "تمت إضافة الفيديو بنجاح");
    }

    [HttpPut("videos/{id:guid}")]
    public async Task<IActionResult> UpdateVideo(Guid id, [FromBody] CreateVideoRequest request, CancellationToken cancellationToken)
    {
        var video = await _mediator.Send(new UpdateVideoCommand(TeacherId, id, request.Title, request.YouTubeUrl, request.Grade), cancellationToken);
        return Success(video, "تم تحديث الفيديو بنجاح");
    }

    [HttpDelete("videos/{id:guid}")]
    public async Task<IActionResult> DeleteVideo(Guid id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteVideoCommand(TeacherId, id), cancellationToken);
        return Success<object?>(null, "تم حذف الفيديو من المنصة (يبقى على يوتيوب كما هو)");
    }

    // ---------- YouTube channel linking ----------
    [HttpGet("youtube/status")]
    public async Task<IActionResult> YouTubeStatus(CancellationToken cancellationToken)
    {
        var status = await _mediator.Send(new GetYouTubeStatusQuery(TeacherId), cancellationToken);
        return Success(status);
    }

    [HttpGet("youtube/connect")]
    public async Task<IActionResult> YouTubeConnect([FromQuery] string? returnUrl, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && !IsAllowedReturnUrl(returnUrl))
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                ["returnUrl"] = new[] { "وجهة إعادة التوجيه غير مسموحة" }
            });
        }

        var result = await _mediator.Send(new ConnectYouTubeQuery(TeacherId, Current.SessionId, returnUrl), cancellationToken);
        return Success(result);
    }

    [HttpGet("youtube/callback")]
    public async Task<IActionResult> YouTubeCallback([FromQuery] string? code, [FromQuery] string? state, [FromQuery] string? error, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(error) || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                ["code"] = new[] { "تم إلغاء ربط القناة أو انتهت الجلسة. أعد المحاولة" }
            });
        }

        var (status, returnUrl) = await _mediator.Send(
            new HandleYouTubeCallbackCommand(code, state, TeacherId, Current.SessionId), cancellationToken);

        if (!string.IsNullOrWhiteSpace(returnUrl) && IsAllowedReturnUrl(returnUrl))
            return Redirect(AppendQuery(returnUrl, "youtube", "connected"));

        return Success(status, "تم ربط قناة يوتيوب بنجاح");
    }

    [HttpDelete("youtube/disconnect")]
    public async Task<IActionResult> YouTubeDisconnect(CancellationToken cancellationToken)
    {
        await _mediator.Send(new DisconnectYouTubeCommand(TeacherId), cancellationToken);
        return Success<object?>(null, "تم قطع ربط القناة");
    }

    // ---------- Direct-to-YouTube resumable uploads ----------
    [HttpPost("youtube/uploads/initiate")]
    [ProducesResponseType(typeof(ApiResponse<InitiateUploadResult>), StatusCodes.Status201Created)]
    public async Task<IActionResult> InitiateUpload([FromBody] InitiateUploadRequest request, CancellationToken cancellationToken)
    {
        var origin = Request.Headers["Origin"].FirstOrDefault();
        var result = await _mediator.Send(new InitiateYouTubeUploadCommand(
            TeacherId, request.Title, request.Grade, request.ContentType, request.FileSizeBytes, request.MadeForKids, origin), cancellationToken);
        return Created($"/api/v1/teacher/youtube/uploads/{result.UploadId}", result, "تم إنشاء جلسة الرفع. ارفع الملف مباشرة إلى uploadUrl");
    }

    [HttpPost("youtube/uploads/complete")]
    public async Task<IActionResult> CompleteUpload([FromBody] CompleteUploadRequest request, CancellationToken cancellationToken)
    {
        var video = await _mediator.Send(new CompleteYouTubeUploadCommand(TeacherId, request.UploadId, request.YouTubeVideoId), cancellationToken);
        return Success(video, "تم تأكيد الفيديو على يوتيوب وأصبح مرئياً لطلاب الصف");
    }

    [HttpGet("youtube/uploads")]
    public async Task<IActionResult> ListUploads(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ListYouTubeUploadsQuery(TeacherId), cancellationToken);
        return Success(result);
    }

    [HttpGet("youtube/uploads/{id:guid}/resume-url")]
    public async Task<IActionResult> ResumeUrl(Guid id, CancellationToken cancellationToken)
    {
        var uploadUrl = await _mediator.Send(new GetUploadResumeUrlQuery(TeacherId, id), cancellationToken);
        return Success(new { uploadUrl }, "رابط استكمال الرفع");
    }

    private bool IsAllowedReturnUrl(string returnUrl)
    {
        if (!Uri.TryCreate(returnUrl, UriKind.Absolute, out var uri)) return false;
        var origin = $"{uri.Scheme}://{uri.Authority}";
        return _options.Value.AllowedOrigins.Any(o => string.Equals(o.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase));
    }

    private static string AppendQuery(string url, string key, string value)
    {
        var separator = url.Contains('?') ? "&" : "?";
        return $"{url}{separator}{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}";
    }
}
