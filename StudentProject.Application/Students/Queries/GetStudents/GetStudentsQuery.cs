using MediatR;
using StudentProject.Application.Pagination;
using StudentProject.Application.DTOs;

namespace StudentProject.Application.Students.Queries.GetStudents;

public record GetStudentsQuery(PaginationParams Params) : IRequest<PagedResult<StudentDto>>;