using FluentValidation;
using MediatR;
using StudentProject.Application.Common;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Application.Common.Models;
using StudentProject.Application.DTOs;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Application.TeacherStudents;

/// <summary>TeacherId always comes from the session claims, never from the request.</summary>
public sealed record GetTeacherStudentsQuery(Guid TeacherId, string? Grade, string? Search, int Page, int PageSize)
    : IRequest<PagedResult<StudentDto>>;

public sealed class GetTeacherStudentsQueryHandler : IRequestHandler<GetTeacherStudentsQuery, PagedResult<StudentDto>>
{
    private readonly IStudentRepository _students;
    public GetTeacherStudentsQueryHandler(IStudentRepository students) => _students = students;

    public async Task<PagedResult<StudentDto>> Handle(GetTeacherStudentsQuery request, CancellationToken cancellationToken)
    {
        if (request.Grade is not null && !StudentProject.Domain.ValueObjects.GradeCatalog.IsValid(request.Grade))
            throw new ValidationAppException(new Dictionary<string, string[]> { ["grade"] = new[] { "صف غير معروف" } });

        var (items, total) = await _students.GetPagedByTeacherAsync(request.TeacherId, request.Grade, request.Search, request.Page, request.PageSize, cancellationToken);
        return new PagedResult<StudentDto>
        {
            Items = items.Select(s => s.ToDto()).ToList(),
            PageNumber = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}

public sealed record GetGradesQuery(Guid TeacherId) : IRequest<IReadOnlyList<GradeDto>>;

public sealed class GetGradesQueryHandler : IRequestHandler<GetGradesQuery, IReadOnlyList<GradeDto>>
{
    private readonly IGradeRepository _grades;
    private readonly IStudentRepository _students;

    public GetGradesQueryHandler(IGradeRepository grades, IStudentRepository students)
    {
        _grades = grades;
        _students = students;
    }

    public async Task<IReadOnlyList<GradeDto>> Handle(GetGradesQuery request, CancellationToken cancellationToken)
    {
        var grades = await _grades.GetAllAsync(cancellationToken);
        var result = new List<GradeDto>();
        foreach (var grade in grades)
        {
            var students = await _students.GetByTeacherAndGradeAsync(request.TeacherId, grade.Name, cancellationToken);
            result.Add(new GradeDto(grade.Name, students.Count));
        }
        return result;
    }
}

public sealed record CreateStudentCommand(Guid TeacherId, string FullName, string Username, string Password, string Grade)
    : IRequest<StudentDto>;

public sealed class CreateStudentCommandValidator : AbstractValidator<CreateStudentCommand>
{
    public CreateStudentCommandValidator()
    {
        RuleFor(x => x.FullName).FullName();
        RuleFor(x => x.Username).Username();
        RuleFor(x => x.Password).Password();
        RuleFor(x => x.Grade).GradeName();
    }
}

public sealed class CreateStudentCommandHandler : IRequestHandler<CreateStudentCommand, StudentDto>
{
    private readonly IStudentRepository _students;
    private readonly ITeacherRepository _teachers;
    private readonly IAdminUserRepository _admins;
    private readonly IGradeRepository _grades;
    private readonly IPasswordHasher _passwordHasher;
    private readonly TimeProvider _clock;

    public CreateStudentCommandHandler(IStudentRepository students, ITeacherRepository teachers, IAdminUserRepository admins, IGradeRepository grades, IPasswordHasher passwordHasher, TimeProvider clock)
    {
        _students = students;
        _teachers = teachers;
        _admins = admins;
        _grades = grades;
        _passwordHasher = passwordHasher;
        _clock = clock;
    }

    public async Task<StudentDto> Handle(CreateStudentCommand request, CancellationToken cancellationToken)
    {
        await UsernameGuard.EnsureUniqueAsync(request.Username, _admins, _teachers, _students, cancellationToken);
        var grade = await _grades.GetByNameAsync(request.Grade, cancellationToken)
            ?? throw new ValidationAppException(new Dictionary<string, string[]> { ["grade"] = new[] { "صف غير معروف" } });

        var student = new Student
        {
            Id = Guid.NewGuid(),
            FullName = request.FullName.Trim(),
            Username = request.Username.Trim(),
            UsernameNormalized = UsernameRules.Normalize(request.Username),
            PasswordHash = _passwordHasher.Hash(request.Password),
            TeacherId = request.TeacherId,
            GradeId = grade.Id,
            Grade = grade,
            IsActive = true,
            CreatedAt = _clock.GetUtcNow().UtcDateTime
        };

        await _students.AddAsync(student, cancellationToken);
        return student.ToDto();
    }
}

public sealed record UpdateStudentCommand(Guid TeacherId, Guid StudentId, string FullName, string Grade) : IRequest<StudentDto>;

public sealed class UpdateStudentCommandValidator : AbstractValidator<UpdateStudentCommand>
{
    public UpdateStudentCommandValidator()
    {
        RuleFor(x => x.FullName).FullName();
        RuleFor(x => x.Grade).GradeName();
    }
}

public sealed class UpdateStudentCommandHandler : IRequestHandler<UpdateStudentCommand, StudentDto>
{
    private readonly IStudentRepository _students;
    private readonly IGradeRepository _grades;

    public UpdateStudentCommandHandler(IStudentRepository students, IGradeRepository grades)
    {
        _students = students;
        _grades = grades;
    }

    public async Task<StudentDto> Handle(UpdateStudentCommand request, CancellationToken cancellationToken)
    {
        var student = await LoadOwnStudentAsync(request.TeacherId, request.StudentId, _students, cancellationToken);
        var grade = await _grades.GetByNameAsync(request.Grade, cancellationToken)
            ?? throw new ValidationAppException(new Dictionary<string, string[]> { ["grade"] = new[] { "صف غير معروف" } });

        student.FullName = request.FullName.Trim();
        student.GradeId = grade.Id;
        student.Grade = grade;
        await _students.UpdateAsync(student, cancellationToken);
        return student.ToDto();
    }

    internal static async Task<Student> LoadOwnStudentAsync(Guid teacherId, Guid studentId, IStudentRepository students, CancellationToken cancellationToken)
    {
        var student = await students.GetByIdAsync(studentId, cancellationToken);
        if (student is null || student.TeacherId != teacherId)
            throw new NotFoundException("الطالب غير موجود");
        return student;
    }
}

/// <summary>Helper kept separate so every teacher-student handler shares the same isolation rule.</summary>
public static class OwnStudentLoader
{
    public static Task<Student> LoadAsync(Guid teacherId, Guid studentId, IStudentRepository students, CancellationToken cancellationToken) =>
        UpdateStudentCommandHandler.LoadOwnStudentAsync(teacherId, studentId, students, cancellationToken);
}

public sealed record SetStudentStatusCommand(Guid TeacherId, Guid StudentId, bool IsActive) : IRequest<StudentDto>;
public sealed record SetStudentPasswordCommand(Guid TeacherId, Guid StudentId, string NewPassword) : IRequest<StudentDto>;
public sealed record DeleteStudentCommand(Guid TeacherId, Guid StudentId, bool Confirm) : IRequest<Unit>;

public sealed class SetStudentPasswordCommandValidator : AbstractValidator<SetStudentPasswordCommand>
{
    public SetStudentPasswordCommandValidator() => RuleFor(x => x.NewPassword).Password();
}

public sealed class DeleteStudentCommandValidator : AbstractValidator<DeleteStudentCommand>
{
    public DeleteStudentCommandValidator() =>
        RuleFor(x => x.Confirm).Must(c => c).WithMessage("يجب تأكيد الحذف النهائي");
}

public sealed class SetStudentStatusCommandHandler : IRequestHandler<SetStudentStatusCommand, StudentDto>
{
    private readonly IStudentRepository _students;
    private readonly ISessionService _sessions;

    public SetStudentStatusCommandHandler(IStudentRepository students, ISessionService sessions)
    {
        _students = students;
        _sessions = sessions;
    }

    public async Task<StudentDto> Handle(SetStudentStatusCommand request, CancellationToken cancellationToken)
    {
        var student = await OwnStudentLoader.LoadAsync(request.TeacherId, request.StudentId, _students, cancellationToken);
        student.IsActive = request.IsActive;
        await _students.UpdateAsync(student, cancellationToken);

        if (!request.IsActive)
            await _sessions.RevokeAllForUserAsync(UserRole.Student, student.Id, cancellationToken);

        return student.ToDto();
    }
}

public sealed class SetStudentPasswordCommandHandler : IRequestHandler<SetStudentPasswordCommand, StudentDto>
{
    private readonly IStudentRepository _students;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISessionService _sessions;

    public SetStudentPasswordCommandHandler(IStudentRepository students, IPasswordHasher passwordHasher, ISessionService sessions)
    {
        _students = students;
        _passwordHasher = passwordHasher;
        _sessions = sessions;
    }

    public async Task<StudentDto> Handle(SetStudentPasswordCommand request, CancellationToken cancellationToken)
    {
        var student = await OwnStudentLoader.LoadAsync(request.TeacherId, request.StudentId, _students, cancellationToken);
        student.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        student.FailedLoginCount = 0;
        student.LockedUntilUtc = null;
        await _students.UpdateAsync(student, cancellationToken);
        await _sessions.RevokeAllForUserAsync(UserRole.Student, student.Id, cancellationToken);
        return student.ToDto();
    }
}

public sealed class DeleteStudentCommandHandler : IRequestHandler<DeleteStudentCommand, Unit>
{
    private readonly IStudentRepository _students;
    private readonly ISessionService _sessions;

    public DeleteStudentCommandHandler(IStudentRepository students, ISessionService sessions)
    {
        _students = students;
        _sessions = sessions;
    }

    public async Task<Unit> Handle(DeleteStudentCommand request, CancellationToken cancellationToken)
    {
        var student = await OwnStudentLoader.LoadAsync(request.TeacherId, request.StudentId, _students, cancellationToken);
        await _sessions.RevokeAllForUserAsync(UserRole.Student, student.Id, cancellationToken);
        await _students.DeleteAsync(student, cancellationToken);
        return Unit.Value;
    }
}

public sealed record PromoteGradeCommand(Guid TeacherId, string Grade, string TargetGrade) : IRequest<PromoteGradeResult>;
public sealed record DeactivateGradeCommand(Guid TeacherId, string Grade, bool Confirm) : IRequest<DeactivateGradeResult>;

public sealed class PromoteGradeCommandValidator : AbstractValidator<PromoteGradeCommand>
{
    public PromoteGradeCommandValidator()
    {
        RuleFor(x => x.Grade).GradeName();
        RuleFor(x => x.TargetGrade).GradeName()
            .Must((cmd, target) => target != cmd.Grade).WithMessage("الصف الهدف يجب أن يكون مختلفاً عن الصف الحالي");
    }
}

public sealed class DeactivateGradeCommandValidator : AbstractValidator<DeactivateGradeCommand>
{
    public DeactivateGradeCommandValidator()
    {
        RuleFor(x => x.Grade).GradeName();
        RuleFor(x => x.Confirm).Must(c => c).WithMessage("يجب تأكيد إيقاف الصف كاملاً");
    }
}

public sealed class PromoteGradeCommandHandler : IRequestHandler<PromoteGradeCommand, PromoteGradeResult>
{
    private readonly IStudentRepository _students;
    private readonly IGradeRepository _grades;

    public PromoteGradeCommandHandler(IStudentRepository students, IGradeRepository grades)
    {
        _students = students;
        _grades = grades;
    }

    public async Task<PromoteGradeResult> Handle(PromoteGradeCommand request, CancellationToken cancellationToken)
    {
        var target = await _grades.GetByNameAsync(request.TargetGrade, cancellationToken)
            ?? throw new ValidationAppException(new Dictionary<string, string[]> { ["targetGrade"] = new[] { "صف غير معروف" } });

        var students = await _students.GetByTeacherAndGradeAsync(request.TeacherId, request.Grade, cancellationToken);
        foreach (var student in students)
        {
            student.GradeId = target.Id;
            student.Grade = target;
        }
        await _students.UpdateManyAsync(students, cancellationToken);

        return new PromoteGradeResult(students.Count, request.Grade, request.TargetGrade);
    }
}

public sealed class DeactivateGradeCommandHandler : IRequestHandler<DeactivateGradeCommand, DeactivateGradeResult>
{
    private readonly IStudentRepository _students;
    private readonly ISessionService _sessions;

    public DeactivateGradeCommandHandler(IStudentRepository students, ISessionService sessions)
    {
        _students = students;
        _sessions = sessions;
    }

    public async Task<DeactivateGradeResult> Handle(DeactivateGradeCommand request, CancellationToken cancellationToken)
    {
        var students = await _students.GetByTeacherAndGradeAsync(request.TeacherId, request.Grade, cancellationToken);
        var active = students.Where(s => s.IsActive).ToList();
        foreach (var student in active)
            student.IsActive = false;
        await _students.UpdateManyAsync(active, cancellationToken);
        foreach (var student in active)
            await _sessions.RevokeAllForUserAsync(UserRole.Student, student.Id, cancellationToken);

        return new DeactivateGradeResult(active.Count, request.Grade);
    }
}
