using MediatR;
using StudentProject.Application.DTOs;

namespace StudentProject.Application.Students.Queries.GetStudentById;

public record GetStudentByIdQuery(Guid Id) : IRequest<StudentDto?>;