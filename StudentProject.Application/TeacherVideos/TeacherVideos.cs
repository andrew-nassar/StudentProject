using FluentValidation;
using MediatR;
using StudentProject.Application.Common;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.Common.Models;
using StudentProject.Application.DTOs;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Application.TeacherVideos;

public sealed record GetTeacherVideosQuery(Guid TeacherId, string? Grade, int Page, int PageSize)
    : IRequest<PagedResult<VideoDto>>;

public sealed class GetTeacherVideosQueryHandler : IRequestHandler<GetTeacherVideosQuery, PagedResult<VideoDto>>
{
    private readonly IVideoRepository _videos;
    public GetTeacherVideosQueryHandler(IVideoRepository videos) => _videos = videos;

    public async Task<PagedResult<VideoDto>> Handle(GetTeacherVideosQuery request, CancellationToken cancellationToken)
    {
        var (items, total) = await _videos.GetPagedByTeacherAsync(request.TeacherId, request.Grade, request.Page, request.PageSize, cancellationToken);
        return new PagedResult<VideoDto>
        {
            Items = items.Select(v => v.ToDto()).ToList(),
            PageNumber = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}

public sealed record CreateVideoCommand(Guid TeacherId, string Title, string YouTubeUrl, string Grade) : IRequest<VideoDto>;

public sealed class CreateVideoCommandValidator : AbstractValidator<CreateVideoCommand>
{
    public CreateVideoCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("عنوان الفيديو مطلوب").MaximumLength(200).WithMessage("العنوان طويل جداً");
        RuleFor(x => x.YouTubeUrl).Must(YouTubeUrlParser.IsValid).WithMessage("رابط يوتيوب غير صحيح");
        RuleFor(x => x.Grade).GradeName();
    }
}

public sealed class CreateVideoCommandHandler : IRequestHandler<CreateVideoCommand, VideoDto>
{
    private readonly IVideoRepository _videos;
    private readonly IGradeRepository _grades;
    private readonly TimeProvider _clock;

    public CreateVideoCommandHandler(IVideoRepository videos, IGradeRepository grades, TimeProvider clock)
    {
        _videos = videos;
        _grades = grades;
        _clock = clock;
    }

    public async Task<VideoDto> Handle(CreateVideoCommand request, CancellationToken cancellationToken)
    {
        var grade = await _grades.GetByNameAsync(request.Grade, cancellationToken)
            ?? throw new ValidationAppException(new Dictionary<string, string[]> { ["grade"] = new[] { "صف غير معروف" } });

        var video = new Video
        {
            Id = Guid.NewGuid(),
            Title = request.Title.Trim(),
            YouTubeUrl = YouTubeUrlParser.WatchUrl(YouTubeUrlParser.TryGetVideoId(request.YouTubeUrl)!),
            YouTubeVideoId = YouTubeUrlParser.TryGetVideoId(request.YouTubeUrl),
            TeacherId = request.TeacherId,
            GradeId = grade.Id,
            Grade = grade,
            IsActive = true,
            CreatedAt = _clock.GetUtcNow().UtcDateTime
        };

        await _videos.AddAsync(video, cancellationToken);
        return video.ToDto();
    }
}

public sealed record UpdateVideoCommand(Guid TeacherId, Guid VideoId, string Title, string YouTubeUrl, string Grade) : IRequest<VideoDto>;

public sealed class UpdateVideoCommandValidator : AbstractValidator<UpdateVideoCommand>
{
    public UpdateVideoCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("عنوان الفيديو مطلوب").MaximumLength(200).WithMessage("العنوان طويل جداً");
        RuleFor(x => x.YouTubeUrl).Must(YouTubeUrlParser.IsValid).WithMessage("رابط يوتيوب غير صحيح");
        RuleFor(x => x.Grade).GradeName();
    }
}

public sealed class UpdateVideoCommandHandler : IRequestHandler<UpdateVideoCommand, VideoDto>
{
    private readonly IVideoRepository _videos;
    private readonly IGradeRepository _grades;

    public UpdateVideoCommandHandler(IVideoRepository videos, IGradeRepository grades)
    {
        _videos = videos;
        _grades = grades;
    }

    public async Task<VideoDto> Handle(UpdateVideoCommand request, CancellationToken cancellationToken)
    {
        var video = await LoadOwnVideoAsync(request.TeacherId, request.VideoId, _videos, cancellationToken);
        var grade = await _grades.GetByNameAsync(request.Grade, cancellationToken)
            ?? throw new ValidationAppException(new Dictionary<string, string[]> { ["grade"] = new[] { "صف غير معروف" } });

        video.Title = request.Title.Trim();
        video.YouTubeUrl = YouTubeUrlParser.WatchUrl(YouTubeUrlParser.TryGetVideoId(request.YouTubeUrl)!);
        video.YouTubeVideoId = YouTubeUrlParser.TryGetVideoId(request.YouTubeUrl);
        video.GradeId = grade.Id;
        video.Grade = grade;
        await _videos.UpdateAsync(video, cancellationToken);
        return video.ToDto();
    }

    internal static async Task<Video> LoadOwnVideoAsync(Guid teacherId, Guid videoId, IVideoRepository videos, CancellationToken cancellationToken)
    {
        var video = await videos.GetByIdAsync(videoId, cancellationToken);
        if (video is null || video.TeacherId != teacherId)
            throw new NotFoundException("الفيديو غير موجود");
        return video;
    }
}

public sealed record DeleteVideoCommand(Guid TeacherId, Guid VideoId) : IRequest<Unit>;

public sealed class DeleteVideoCommandHandler : IRequestHandler<DeleteVideoCommand, Unit>
{
    private readonly IVideoRepository _videos;
    public DeleteVideoCommandHandler(IVideoRepository videos) => _videos = videos;

    public async Task<Unit> Handle(DeleteVideoCommand request, CancellationToken cancellationToken)
    {
        var video = await UpdateVideoCommandHandler.LoadOwnVideoAsync(request.TeacherId, request.VideoId, _videos, cancellationToken);
        // Platform-only delete: the video itself stays on the teacher's YouTube channel.
        await _videos.DeleteAsync(video, cancellationToken);
        return Unit.Value;
    }
}
