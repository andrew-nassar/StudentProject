using MediatR;
using StudentProject.Application.Pagination;
using StudentProject.Application.DTOs;

namespace StudentProject.Application.Teachers.Queries.GetTeachers;

public record GetTeachersQuery(PaginationParams Params) : IRequest<PagedResult<TeacherDto>>;