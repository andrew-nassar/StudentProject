using System.Security.Cryptography;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;
using StudentProject.Application.Common;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Application.Common.Models;
using StudentProject.Application.DTOs;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Application.YouTube;

public sealed record ConnectYouTubeQuery(Guid TeacherId, Guid SessionId, string? ReturnUrl) : IRequest<ConnectYouTubeResult>;
public sealed record HandleYouTubeCallbackCommand(string Code, string State, Guid TeacherId, Guid SessionId)
    : IRequest<(YouTubeStatusDto Status, string? ReturnUrl)>;
public sealed record GetYouTubeStatusQuery(Guid TeacherId) : IRequest<YouTubeStatusDto>;
public sealed record DisconnectYouTubeCommand(Guid TeacherId) : IRequest<Unit>;
public sealed record InitiateYouTubeUploadCommand(Guid TeacherId, string Title, string Grade, string ContentType, long FileSizeBytes, bool MadeForKids, string? Origin)
    : IRequest<InitiateUploadResult>;
public sealed record CompleteYouTubeUploadCommand(Guid TeacherId, Guid UploadId, string YouTubeVideoId) : IRequest<VideoDto>;
public sealed record ListYouTubeUploadsQuery(Guid TeacherId) : IRequest<IReadOnlyList<VideoUploadDto>>;
public sealed record GetUploadResumeUrlQuery(Guid TeacherId, Guid UploadId) : IRequest<string>;

public sealed class InitiateYouTubeUploadCommandValidator : AbstractValidator<InitiateYouTubeUploadCommand>
{
    private static readonly string[] AllowedContentTypes =
    {
        "video/mp4", "video/quicktime", "video/x-matroska", "video/webm", "video/mpeg", "video/avi", "video/x-msvideo"
    };

    public InitiateYouTubeUploadCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("عنوان الفيديو مطلوب").MaximumLength(200).WithMessage("العنوان طويل جداً");
        RuleFor(x => x.Grade).GradeName();
        RuleFor(x => x.ContentType)
            .NotEmpty().WithMessage("نوع الملف مطلوب")
            .Must(c => AllowedContentTypes.Contains(c.ToLowerInvariant()))
            .WithMessage("نوع الملف غير مدعوم. استخدم MP4 أو MOV أو MKV أو WebM");
        RuleFor(x => x.FileSizeBytes)
            .GreaterThan(0).WithMessage("حجم الملف يجب أن يكون أكبر من صفر")
            .LessThanOrEqualTo(256L * 1024 * 1024 * 1024).WithMessage("حجم الملف يتجاوز الحد الأقصى ليوتيوب");
    }
}

public sealed class CompleteYouTubeUploadCommandValidator : AbstractValidator<CompleteYouTubeUploadCommand>
{
    public CompleteYouTubeUploadCommandValidator()
    {
        RuleFor(x => x.YouTubeVideoId).NotEmpty().WithMessage("معرف الفيديو مطلوب");
    }
}

public sealed class ConnectYouTubeQueryHandler : IRequestHandler<ConnectYouTubeQuery, ConnectYouTubeResult>
{
    private readonly IYouTubeService _youTube;
    private readonly IYouTubeOAuthStateRepository _states;
    private readonly TimeProvider _clock;

    public ConnectYouTubeQueryHandler(IYouTubeService youTube, IYouTubeOAuthStateRepository states, TimeProvider clock)
    {
        _youTube = youTube;
        _states = states;
        _clock = clock;
    }

    public async Task<ConnectYouTubeResult> Handle(ConnectYouTubeQuery request, CancellationToken cancellationToken)
    {
        if (!_youTube.IsConfigured)
            throw YouTubeApiException.NotConfigured();

        var state = Base64Url.Encode(RandomNumberGenerator.GetBytes(32));
        var now = _clock.GetUtcNow().UtcDateTime;
        await _states.AddAsync(new YouTubeOAuthState
        {
            Id = Guid.NewGuid(),
            StateHash = Hash(state),
            TeacherId = request.TeacherId,
            SessionId = request.SessionId,
            ReturnUrl = request.ReturnUrl,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(10)
        }, cancellationToken);

        return new ConnectYouTubeResult(_youTube.BuildAuthorizationUrl(state));
    }

    internal static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));
}

public sealed class HandleYouTubeCallbackCommandHandler : IRequestHandler<HandleYouTubeCallbackCommand, (YouTubeStatusDto, string?)>
{
    private readonly IYouTubeService _youTube;
    private readonly IYouTubeOAuthStateRepository _states;
    private readonly IYouTubeChannelRepository _channels;
    private readonly ISecretProtector _protector;
    private readonly TimeProvider _clock;

    public HandleYouTubeCallbackCommandHandler(
        IYouTubeService youTube,
        IYouTubeOAuthStateRepository states,
        IYouTubeChannelRepository channels,
        ISecretProtector protector,
        TimeProvider clock)
    {
        _youTube = youTube;
        _states = states;
        _channels = channels;
        _protector = protector;
        _clock = clock;
    }

    public async Task<(YouTubeStatusDto, string?)> Handle(HandleYouTubeCallbackCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var state = await _states.GetByStateHashAsync(ConnectYouTubeQueryHandler.Hash(request.State), cancellationToken);

        if (state is null || state.UsedAt is not null || state.ExpiresAt <= now ||
            state.TeacherId != request.TeacherId || state.SessionId != request.SessionId)
        {
            throw new ForbiddenAppException("رابط ربط القناة غير صالح أو منتهٍ. أعد المحاولة من صفحة الفيديوهات");
        }

        state.UsedAt = now;
        await _states.UpdateAsync(state, cancellationToken);

        if (!_youTube.IsConfigured)
            throw YouTubeApiException.NotConfigured();

        var tokens = await _youTube.ExchangeCodeAsync(request.Code, cancellationToken);
        var accessToken = tokens.AccessToken
            ?? await _youTube.RefreshAccessTokenAsync(tokens.RefreshToken, cancellationToken);
        var channel = await _youTube.GetConnectedChannelAsync(accessToken, cancellationToken);

        var existing = await _channels.GetByTeacherIdAsync(request.TeacherId, cancellationToken);
        var now2 = _clock.GetUtcNow().UtcDateTime;
        var row = existing ?? new TeacherYouTubeChannel { Id = Guid.NewGuid(), TeacherId = request.TeacherId, ConnectedAt = now2 };
        row.ChannelId = channel.ChannelId;
        row.ChannelTitle = channel.Title;
        row.EncryptedRefreshToken = _protector.Protect(tokens.RefreshToken);
        row.UpdatedAt = now2;
        await _channels.UpsertAsync(row, cancellationToken);

        var status = new YouTubeStatusDto(true, row.ChannelId, row.ChannelTitle, row.ConnectedAt);
        return (status, state.ReturnUrl);
    }
}

public sealed class GetYouTubeStatusQueryHandler : IRequestHandler<GetYouTubeStatusQuery, YouTubeStatusDto>
{
    private readonly IYouTubeChannelRepository _channels;
    public GetYouTubeStatusQueryHandler(IYouTubeChannelRepository channels) => _channels = channels;

    public async Task<YouTubeStatusDto> Handle(GetYouTubeStatusQuery request, CancellationToken cancellationToken)
    {
        var channel = await _channels.GetByTeacherIdAsync(request.TeacherId, cancellationToken);
        return channel is null
            ? new YouTubeStatusDto(false, null, null, null)
            : new YouTubeStatusDto(true, channel.ChannelId, channel.ChannelTitle, channel.ConnectedAt);
    }
}

public sealed class DisconnectYouTubeCommandHandler : IRequestHandler<DisconnectYouTubeCommand, Unit>
{
    private readonly IYouTubeChannelRepository _channels;
    private readonly IYouTubeService _youTube;
    private readonly ISecretProtector _protector;

    public DisconnectYouTubeCommandHandler(IYouTubeChannelRepository channels, IYouTubeService youTube, ISecretProtector protector)
    {
        _channels = channels;
        _youTube = youTube;
        _protector = protector;
    }

    public async Task<Unit> Handle(DisconnectYouTubeCommand request, CancellationToken cancellationToken)
    {
        var channel = await _channels.GetByTeacherIdAsync(request.TeacherId, cancellationToken);
        if (channel is not null)
        {
            try { await _youTube.RevokeTokenAsync(_protector.Unprotect(channel.EncryptedRefreshToken), cancellationToken); }
            catch { /* best effort: local disconnect must succeed regardless */ }
            await _channels.DeleteByTeacherIdAsync(request.TeacherId, cancellationToken);
        }
        return Unit.Value;
    }
}

public sealed class InitiateYouTubeUploadCommandHandler : IRequestHandler<InitiateYouTubeUploadCommand, InitiateUploadResult>
{
    private readonly IYouTubeService _youTube;
    private readonly IYouTubeChannelRepository _channels;
    private readonly IVideoUploadRepository _uploads;
    private readonly ISecretProtector _protector;
    private readonly YouTubeOptions _options;
    private readonly TimeProvider _clock;

    public InitiateYouTubeUploadCommandHandler(
        IYouTubeService youTube,
        IYouTubeChannelRepository channels,
        IVideoUploadRepository uploads,
        ISecretProtector protector,
        IOptions<YouTubeOptions> options,
        TimeProvider clock)
    {
        _youTube = youTube;
        _channels = channels;
        _uploads = uploads;
        _protector = protector;
        _options = options.Value;
        _clock = clock;
    }

    public async Task<InitiateUploadResult> Handle(InitiateYouTubeUploadCommand request, CancellationToken cancellationToken)
    {
        if (!_youTube.IsConfigured)
            throw YouTubeApiException.NotConfigured();

        var channel = await _channels.GetByTeacherIdAsync(request.TeacherId, cancellationToken)
            ?? throw YouTubeApiException.NotConnected();

        var now = _clock.GetUtcNow().UtcDateTime;
        var initiatedToday = await _uploads.CountInitiatedOnAsync(now.Date, cancellationToken);
        if (initiatedToday >= _options.DailyUploadQuota)
            throw YouTubeApiException.QuotaExceeded();

        var accessToken = await GetAccessTokenAsync(channel, cancellationToken);

        var initiation = await _youTube.InitiateResumableUploadAsync(
            accessToken,
            new YouTubeUploadRequest(request.Title.Trim(), request.MadeForKids, request.ContentType, request.FileSizeBytes),
            request.Origin,
            cancellationToken);

        var upload = new VideoUpload
        {
            Id = Guid.NewGuid(),
            TeacherId = request.TeacherId,
            Title = request.Title.Trim(),
            GradeName = request.Grade,
            MadeForKids = request.MadeForKids,
            ContentType = request.ContentType,
            FileSizeBytes = request.FileSizeBytes,
            EncryptedUploadUrl = _protector.Protect(initiation.UploadUrl),
            Status = VideoUploadStatus.Pending,
            InitiatedAt = now,
            ExpiresAt = now.AddDays(7)
        };
        await _uploads.AddAsync(upload, cancellationToken);

        return new InitiateUploadResult(upload.Id, initiation.UploadUrl, upload.ExpiresAt);
    }

    internal async Task<string> GetAccessTokenAsync(TeacherYouTubeChannel channel, CancellationToken cancellationToken)
    {
        var refreshToken = _protector.Unprotect(channel.EncryptedRefreshToken);
        return await _youTube.RefreshAccessTokenAsync(refreshToken, cancellationToken);
    }
}

public sealed class CompleteYouTubeUploadCommandHandler : IRequestHandler<CompleteYouTubeUploadCommand, VideoDto>
{
    private readonly IYouTubeService _youTube;
    private readonly IYouTubeChannelRepository _channels;
    private readonly IVideoUploadRepository _uploads;
    private readonly IVideoRepository _videos;
    private readonly IGradeRepository _grades;
    private readonly ISecretProtector _protector;
    private readonly TimeProvider _clock;

    public CompleteYouTubeUploadCommandHandler(
        IYouTubeService youTube,
        IYouTubeChannelRepository channels,
        IVideoUploadRepository uploads,
        IVideoRepository videos,
        IGradeRepository grades,
        ISecretProtector protector,
        TimeProvider clock)
    {
        _youTube = youTube;
        _channels = channels;
        _uploads = uploads;
        _videos = videos;
        _grades = grades;
        _protector = protector;
        _clock = clock;
    }

    public async Task<VideoDto> Handle(CompleteYouTubeUploadCommand request, CancellationToken cancellationToken)
    {
        if (!_youTube.IsConfigured)
            throw YouTubeApiException.NotConfigured();

        var upload = await _uploads.GetByIdAsync(request.UploadId, cancellationToken);
        if (upload is null || upload.TeacherId != request.TeacherId)
            throw new NotFoundException("جلسة الرفع غير موجودة");

        if (upload.Status == VideoUploadStatus.Completed)
            throw new ConflictException("تم إكمال هذا الرفع من قبل", "UPLOAD_ALREADY_COMPLETED");

        var now = _clock.GetUtcNow().UtcDateTime;
        if (upload.Status != VideoUploadStatus.Pending || upload.ExpiresAt <= now)
        {
            upload.Status = VideoUploadStatus.Expired;
            await _uploads.UpdateAsync(upload, cancellationToken);
            throw new ConflictException("انتهت جلسة الرفع. ابدأ رفعاً جديداً", "UPLOAD_EXPIRED");
        }

        var channel = await _channels.GetByTeacherIdAsync(request.TeacherId, cancellationToken)
            ?? throw YouTubeApiException.NotConnected();

        var accessToken = await _youTube.RefreshAccessTokenAsync(_protector.Unprotect(channel.EncryptedRefreshToken), cancellationToken);
        var videoInfo = await _youTube.GetVideoAsync(accessToken, request.YouTubeVideoId, cancellationToken);

        if (videoInfo is null)
        {
            upload.Status = VideoUploadStatus.Failed;
            await _uploads.UpdateAsync(upload, cancellationToken);
            throw new ConflictException("لم يتم العثور على الفيديو على يوتيوب بعد. انتظر اكتمال المعالجة ثم حاول مرة أخرى", "VIDEO_NOT_FOUND_ON_YOUTUBE");
        }

        if (!string.Equals(videoInfo.ChannelId, channel.ChannelId, StringComparison.Ordinal))
        {
            upload.Status = VideoUploadStatus.Failed;
            await _uploads.UpdateAsync(upload, cancellationToken);
            throw new ForbiddenAppException("الفيديو لا ينتمي إلى قناتك المربوطة");
        }

        if (!string.Equals(videoInfo.PrivacyStatus, "unlisted", StringComparison.OrdinalIgnoreCase))
        {
            upload.Status = VideoUploadStatus.Failed;
            await _uploads.UpdateAsync(upload, cancellationToken);
            throw new ConflictException("الفيديو ليس بخصوصية «غير مدرج» (unlisted). لن يتم عرضه للطلاب", "VIDEO_NOT_UNLISTED");
        }

        var grade = await _grades.GetByNameAsync(upload.GradeName, cancellationToken)
            ?? throw new ValidationAppException(new Dictionary<string, string[]> { ["grade"] = new[] { "صف غير معروف" } });

        var video = new Video
        {
            Id = Guid.NewGuid(),
            Title = upload.Title,
            YouTubeUrl = YouTubeUrlParser.WatchUrl(videoInfo.Id),
            YouTubeVideoId = videoInfo.Id,
            TeacherId = request.TeacherId,
            GradeId = grade.Id,
            Grade = grade,
            IsActive = true,
            CreatedAt = now
        };
        await _videos.AddAsync(video, cancellationToken);

        upload.Status = VideoUploadStatus.Completed;
        upload.YouTubeVideoId = videoInfo.Id;
        upload.CompletedAt = now;
        await _uploads.UpdateAsync(upload, cancellationToken);

        return video.ToDto();
    }
}

public sealed class ListYouTubeUploadsQueryHandler : IRequestHandler<ListYouTubeUploadsQuery, IReadOnlyList<VideoUploadDto>>
{
    private readonly IVideoUploadRepository _uploads;
    public ListYouTubeUploadsQueryHandler(IVideoUploadRepository uploads) => _uploads = uploads;

    public async Task<IReadOnlyList<VideoUploadDto>> Handle(ListYouTubeUploadsQuery request, CancellationToken cancellationToken)
    {
        var uploads = await _uploads.GetByTeacherAsync(request.TeacherId, cancellationToken);
        return uploads.Select(u => new VideoUploadDto(
            u.Id, u.Title, u.GradeName, u.MadeForKids, u.Status.ToString(), u.YouTubeVideoId, u.InitiatedAt, u.ExpiresAt, u.CompletedAt)).ToList();
    }
}

public sealed class GetUploadResumeUrlQueryHandler : IRequestHandler<GetUploadResumeUrlQuery, string>
{
    private readonly IVideoUploadRepository _uploads;
    private readonly ISecretProtector _protector;
    private readonly TimeProvider _clock;

    public GetUploadResumeUrlQueryHandler(IVideoUploadRepository uploads, ISecretProtector protector, TimeProvider clock)
    {
        _uploads = uploads;
        _protector = protector;
        _clock = clock;
    }

    public async Task<string> Handle(GetUploadResumeUrlQuery request, CancellationToken cancellationToken)
    {
        var upload = await _uploads.GetByIdAsync(request.UploadId, cancellationToken);
        if (upload is null || upload.TeacherId != request.TeacherId)
            throw new NotFoundException("جلسة الرفع غير موجودة");
        if (upload.Status != VideoUploadStatus.Pending || upload.EncryptedUploadUrl is null)
            throw new ConflictException("جلسة الرفع لم تعد نشطة", "UPLOAD_NOT_PENDING");
        if (upload.ExpiresAt <= _clock.GetUtcNow().UtcDateTime)
            throw new ConflictException("انتهت جلسة الرفع. ابدأ رفعاً جديداً", "UPLOAD_EXPIRED");
        return _protector.Unprotect(upload.EncryptedUploadUrl);
    }
}

internal static class Base64Url
{
    public static string Encode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
