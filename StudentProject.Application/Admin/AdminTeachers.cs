using FluentValidation;
using MediatR;
using StudentProject.Application.Common;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Application.DTOs;
using StudentProject.Application.Common.Models;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Application.Admin;

public sealed record GetAdminTeachersQuery(string? Search, int Page, int PageSize) : IRequest<PagedResult<TeacherDto>>;

public sealed class GetAdminTeachersQueryHandler : IRequestHandler<GetAdminTeachersQuery, PagedResult<TeacherDto>>
{
    private readonly ITeacherRepository _teachers;
    public GetAdminTeachersQueryHandler(ITeacherRepository teachers) => _teachers = teachers;

    public async Task<PagedResult<TeacherDto>> Handle(GetAdminTeachersQuery request, CancellationToken cancellationToken)
    {
        var (items, total) = await _teachers.GetPagedAsync(request.Search, request.Page, request.PageSize, cancellationToken);
        return new PagedResult<TeacherDto>
        {
            Items = items.Select(t => t.ToDto()).ToList(),
            PageNumber = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}

public sealed record CreateTeacherCommand(string FullName, string Username, string Password) : IRequest<TeacherDto>;

public sealed class CreateTeacherCommandValidator : AbstractValidator<CreateTeacherCommand>
{
    public CreateTeacherCommandValidator()
    {
        RuleFor(x => x.FullName).FullName();
        RuleFor(x => x.Username).Username();
        RuleFor(x => x.Password).Password();
    }
}

public sealed class CreateTeacherCommandHandler : IRequestHandler<CreateTeacherCommand, TeacherDto>
{
    private readonly ITeacherRepository _teachers;
    private readonly IAdminUserRepository _admins;
    private readonly IStudentRepository _students;
    private readonly IPasswordHasher _passwordHasher;
    private readonly TimeProvider _clock;

    public CreateTeacherCommandHandler(ITeacherRepository teachers, IAdminUserRepository admins, IStudentRepository students, IPasswordHasher passwordHasher, TimeProvider clock)
    {
        _teachers = teachers;
        _admins = admins;
        _students = students;
        _passwordHasher = passwordHasher;
        _clock = clock;
    }

    public async Task<TeacherDto> Handle(CreateTeacherCommand request, CancellationToken cancellationToken)
    {
        await UsernameGuard.EnsureUniqueAsync(request.Username, _admins, _teachers, _students, cancellationToken);

        var teacher = new Teacher
        {
            Id = Guid.NewGuid(),
            FullName = request.FullName.Trim(),
            Username = request.Username.Trim(),
            UsernameNormalized = UsernameRules.Normalize(request.Username),
            PasswordHash = _passwordHasher.Hash(request.Password),
            IsActive = true,
            CreatedAt = _clock.GetUtcNow().UtcDateTime
        };

        await _teachers.AddAsync(teacher, cancellationToken);
        return teacher.ToDto();
    }
}

public sealed record SetTeacherStatusCommand(Guid TeacherId, bool IsActive) : IRequest<TeacherDto>;
public sealed record SetTeacherPasswordCommand(Guid TeacherId, string NewPassword) : IRequest<TeacherDto>;

public sealed class SetTeacherPasswordCommandValidator : AbstractValidator<SetTeacherPasswordCommand>
{
    public SetTeacherPasswordCommandValidator() => RuleFor(x => x.NewPassword).Password();
}

public sealed class SetTeacherStatusCommandHandler : IRequestHandler<SetTeacherStatusCommand, TeacherDto>
{
    private readonly ITeacherRepository _teachers;
    private readonly ISessionService _sessions;

    public SetTeacherStatusCommandHandler(ITeacherRepository teachers, ISessionService sessions)
    {
        _teachers = teachers;
        _sessions = sessions;
    }

    public async Task<TeacherDto> Handle(SetTeacherStatusCommand request, CancellationToken cancellationToken)
    {
        var teacher = await _teachers.GetByIdAsync(request.TeacherId, cancellationToken)
            ?? throw new NotFoundException("المدرس غير موجود");

        teacher.IsActive = request.IsActive;
        await _teachers.UpdateAsync(teacher, cancellationToken);

        if (!request.IsActive)
            await _sessions.RevokeAllForUserAsync(UserRole.Teacher, teacher.Id, cancellationToken);

        return teacher.ToDto();
    }
}

public sealed class SetTeacherPasswordCommandHandler : IRequestHandler<SetTeacherPasswordCommand, TeacherDto>
{
    private readonly ITeacherRepository _teachers;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISessionService _sessions;

    public SetTeacherPasswordCommandHandler(ITeacherRepository teachers, IPasswordHasher passwordHasher, ISessionService sessions)
    {
        _teachers = teachers;
        _passwordHasher = passwordHasher;
        _sessions = sessions;
    }

    public async Task<TeacherDto> Handle(SetTeacherPasswordCommand request, CancellationToken cancellationToken)
    {
        var teacher = await _teachers.GetByIdAsync(request.TeacherId, cancellationToken)
            ?? throw new NotFoundException("المدرس غير موجود");

        teacher.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        teacher.FailedLoginCount = 0;
        teacher.LockedUntilUtc = null;
        await _teachers.UpdateAsync(teacher, cancellationToken);
        await _sessions.RevokeAllForUserAsync(UserRole.Teacher, teacher.Id, cancellationToken);

        return teacher.ToDto();
    }
}
