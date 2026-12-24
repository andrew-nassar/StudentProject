using MediatR;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Application.DTOs;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Application.Auth;

public sealed record GetMeQuery(UserRole Role, Guid UserId) : IRequest<UserDto>;
public sealed record GetCsrfTokenQuery(Guid SessionId) : IRequest<CsrfResponseDto>;
public sealed record LogoutCommand(Guid SessionId) : IRequest<Unit>;

public sealed class GetMeQueryHandler : IRequestHandler<GetMeQuery, UserDto>
{
    private readonly IAdminUserRepository _admins;
    private readonly ITeacherRepository _teachers;
    private readonly IStudentRepository _students;

    public GetMeQueryHandler(IAdminUserRepository admins, ITeacherRepository teachers, IStudentRepository students)
    {
        _admins = admins;
        _teachers = teachers;
        _students = students;
    }

    public async Task<UserDto> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        switch (request.Role)
        {
            case UserRole.Admin:
                var admin = await _admins.GetByIdAsync(request.UserId, cancellationToken);
                if (admin is null || !admin.IsActive) throw new UnauthorizedAppException("الحساب موقوف أو غير موجود");
                return new UserDto(admin.Id, admin.Username, admin.FullName, "Admin");
            case UserRole.Teacher:
                var teacher = await _teachers.GetByIdAsync(request.UserId, cancellationToken);
                if (teacher is null || !teacher.IsActive) throw new UnauthorizedAppException("الحساب موقوف أو غير موجود");
                return new UserDto(teacher.Id, teacher.Username, teacher.FullName, "Teacher");
            default:
                var student = await _students.GetByIdAsync(request.UserId, cancellationToken);
                if (student is null || !student.IsActive) throw new UnauthorizedAppException("الحساب موقوف أو غير موجود");
                return new UserDto(student.Id, student.Username, student.FullName, "Student");
        }
    }
}

public sealed class GetCsrfTokenQueryHandler : IRequestHandler<GetCsrfTokenQuery, CsrfResponseDto>
{
    private readonly ISessionService _sessions;

    public GetCsrfTokenQueryHandler(ISessionService sessions) => _sessions = sessions;

    public async Task<CsrfResponseDto> Handle(GetCsrfTokenQuery request, CancellationToken cancellationToken)
    {
        var token = await _sessions.RotateCsrfTokenAsync(request.SessionId, cancellationToken);
        return new CsrfResponseDto(token);
    }
}

public sealed class LogoutCommandHandler : IRequestHandler<LogoutCommand, Unit>
{
    private readonly ISessionService _sessions;

    public LogoutCommandHandler(ISessionService sessions) => _sessions = sessions;

    public async Task<Unit> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        await _sessions.RevokeAsync(request.SessionId, cancellationToken);
        return Unit.Value;
    }
}
