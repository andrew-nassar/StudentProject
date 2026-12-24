using MediatR;
using StudentProject.Application.DTOs;

namespace StudentProject.Application.Videos.Queries.GetVideoById;

public record GetVideoByIdQuery(Guid Id) : IRequest<VideoDto?>;