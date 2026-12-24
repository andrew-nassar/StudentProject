using System.Linq;
using System.Threading;
using MediatR;
using StudentProject.Application.Pagination;
using StudentProject.Application.DTOs;
using StudentProject.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace StudentProject.Application.Videos.Queries.GetVideos;

public class GetVideosQueryHandler : IRequestHandler<GetVideosQuery, PagedResult<VideoDto>>
{
    private readonly IVideoRepository _repository;

    public GetVideosQueryHandler(IVideoRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResult<VideoDto>> Handle(GetVideosQuery request, CancellationToken cancellationToken)
    {
        var query = _repository.GetAllAsNoTracking();

        query = query.ApplyPagination(request.Params);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query.Take(request.Params.PageSize).ToListAsync(cancellationToken);

        var dtos = items.Select(v => new VideoDto
        {
            Id = v.Id,
            Title = v.Title,
            YouTubeUrl = v.YouTubeUrl,
            GradeId = v.GradeId,
            IsActive = v.IsActive,
            CreatedAt = v.CreatedAt
        }).ToList();

        return new PagedResult<VideoDto>
        {
            Items = dtos,
            PageNumber = request.Params.PageNumber,
            PageSize = request.Params.PageSize,
            TotalCount = totalCount
        };
    }
}