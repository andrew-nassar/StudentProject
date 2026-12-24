using MediatR;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.DTOs;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Application.StudentVideos;

/// <summary>TeacherId and GradeId come from the student's session, never from the client.</summary>
public sealed record GetStudentVideosQuery(Guid TeacherId, Guid GradeId) : IRequest<IReadOnlyList<VideoDto>>;
public sealed record GetStudentVideoByIdQuery(Guid TeacherId, Guid GradeId, Guid VideoId) : IRequest<VideoDto>;

public sealed class GetStudentVideosQueryHandler : IRequestHandler<GetStudentVideosQuery, IReadOnlyList<VideoDto>>
{
    private readonly IVideoRepository _videos;
    public GetStudentVideosQueryHandler(IVideoRepository videos) => _videos = videos;

    public async Task<IReadOnlyList<VideoDto>> Handle(GetStudentVideosQuery request, CancellationToken cancellationToken)
    {
        var videos = await _videos.GetByTeacherAndGradeAsync(request.TeacherId, request.GradeId, cancellationToken);
        return videos.Where(v => v.IsActive).Select(v => v.ToDto()).ToList();
    }
}

public sealed class GetStudentVideoByIdQueryHandler : IRequestHandler<GetStudentVideoByIdQuery, VideoDto>
{
    private readonly IVideoRepository _videos;
    public GetStudentVideoByIdQueryHandler(IVideoRepository videos) => _videos = videos;

    public async Task<VideoDto> Handle(GetStudentVideoByIdQuery request, CancellationToken cancellationToken)
    {
        var video = await _videos.GetByIdAsync(request.VideoId, cancellationToken);
        if (video is null || !video.IsActive || video.TeacherId != request.TeacherId || video.GradeId != request.GradeId)
            throw new NotFoundException("الفيديو غير موجود");
        return video.ToDto();
    }
}
