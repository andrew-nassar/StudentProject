using MediatR;
using StudentProject.Application.Pagination;
using StudentProject.Application.DTOs;

namespace StudentProject.Application.Videos.Queries.GetVideos;

public record GetVideosQuery(PaginationParams Params) : IRequest<PagedResult<VideoDto>>;