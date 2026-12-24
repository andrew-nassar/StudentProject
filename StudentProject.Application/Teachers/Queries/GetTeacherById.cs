using MediatR;
using StudentProject.Application.DTOs;

namespace StudentProject.Application.Teachers.Queries.GetTeacherById;

public record GetTeacherByIdQuery(Guid Id) : IRequest<TeacherDto?>;