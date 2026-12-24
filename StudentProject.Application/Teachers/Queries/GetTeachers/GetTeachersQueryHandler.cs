using System.Linq;
using System.Threading;
using MediatR;
using StudentProject.Application.Pagination;
using StudentProject.Application.DTOs;
using StudentProject.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace StudentProject.Application.Teachers.Queries.GetTeachers;

public class GetTeachersQueryHandler : IRequestHandler<GetTeachersQuery, PagedResult<TeacherDto>>
{
    private readonly ITeacherRepository _repository;

    public GetTeachersQueryHandler(ITeacherRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResult<TeacherDto>> Handle(GetTeachersQuery request, CancellationToken cancellationToken)
    {
        var query = _repository.GetAllAsNoTracking();

        query = query.ApplyPagination(request.Params);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query.Take(request.Params.PageSize).ToListAsync(cancellationToken);

        var dtos = items.Select(t => new TeacherDto
        {
            Id = t.Id,
            FullName = t.FullName,
            Username = t.Username,
            IsActive = t.IsActive,
            CreatedAt = t.CreatedAt
        }).ToList();

        return new PagedResult<TeacherDto>
        {
            Items = dtos,
            PageNumber = request.Params.PageNumber,
            PageSize = request.Params.PageSize,
            TotalCount = totalCount
        };
    }
}