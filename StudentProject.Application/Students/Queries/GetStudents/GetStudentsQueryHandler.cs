using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using StudentProject.Application.Pagination;
using StudentProject.Application.DTOs;
using StudentProject.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace StudentProject.Application.Students.Queries.GetStudents;

public class GetStudentsQueryHandler : IRequestHandler<GetStudentsQuery, PagedResult<StudentDto>>
{
    private readonly IStudentRepository _repository;

    public GetStudentsQueryHandler(IStudentRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResult<StudentDto>> Handle(GetStudentsQuery request, CancellationToken cancellationToken)
    {
        var query = _repository.GetAllAsNoTracking();

        query = query.ApplyPagination(request.Params);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query.Take(request.Params.PageSize).ToListAsync(cancellationToken);

        var dtos = items.Select(s => new StudentDto
        {
            Id = s.Id,
            FullName = s.FullName,
            Username = s.Username,
            GradeId = s.GradeId,
            IsActive = s.IsActive,
            CreatedAt = s.CreatedAt
        }).ToList();

        return new PagedResult<StudentDto>
        {
            Items = dtos,
            PageNumber = request.Params.PageNumber,
            PageSize = request.Params.PageSize,
            TotalCount = totalCount
        };
    }
}