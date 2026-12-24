using FluentValidation;
using MediatR;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Application.DTOs;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Application.Auth;

/// <summary>Internal login result. SessionToken goes only into the HttpOnly cookie, never into JSON.</summary>
public sealed record LoginResult(UserDto User, string SessionToken, string CsrfToken);

public sealed record LoginCommand(string Username, string Password) : IRequest<LoginResult>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Username).NotEmpty().WithMessage("اسم المستخدم مطلوب");
        RuleFor(x => x.Password).NotEmpty().WithMessage("كلمة السر مطلوبة");
    }
}

public sealed class LoginCommandHandler : IRequestHandler<LoginCommand, LoginResult>
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    private readonly IAdminUserRepository _admins;
    private readonly ITeacherRepository _teachers;
    private readonly IStudentRepository _students;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISessionService _sessions;
    private readonly TimeProvider _clock;

    public LoginCommandHandler(
        IAdminUserRepository admins,
        ITeacherRepository teachers,
        IStudentRepository students,
        IPasswordHasher passwordHasher,
        ISessionService sessions,
        TimeProvider clock)
    {
        _admins = admins;
        _teachers = teachers;
        _students = students;
        _passwordHasher = passwordHasher;
        _sessions = sessions;
        _clock = clock;
    }

    public async Task<LoginResult> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var normalized = UsernameRules.Normalize(request.Username);

        var admin = await _admins.GetByUsernameNormalizedAsync(normalized, cancellationToken);
        var teacher = admin is null ? await _teachers.GetByUsernameNormalizedAsync(normalized, cancellationToken) : null;
        var student = admin is null && teacher is null ? await _students.GetByUsernameNormalizedAsync(normalized, cancellationToken) : null;

        if (admin is null && teacher is null && student is null)
            throw new UnauthorizedAppException("اسم المستخدم أو كلمة المرور غير صحيحة");

        UserRole role;
        Guid userId;
        Guid? teacherId;
        string fullName;
        string username;
        string passwordHash;
        bool isActive;
        int failedCount;
        DateTime? lockedUntil;

        // NOTE: do not use ??-chains across the three account types — a null
        // LockedUntilUtc / false IsActive on the matched account would fall
        // through to the next (null) account.
        if (admin is not null)
        {
            role = UserRole.Admin; userId = admin.Id; teacherId = null;
            fullName = admin.FullName; username = admin.Username;
            passwordHash = admin.PasswordHash; isActive = admin.IsActive;
            failedCount = admin.FailedLoginCount; lockedUntil = admin.LockedUntilUtc;
        }
        else if (teacher is not null)
        {
            role = UserRole.Teacher; userId = teacher.Id; teacherId = teacher.Id;
            fullName = teacher.FullName; username = teacher.Username;
            passwordHash = teacher.PasswordHash; isActive = teacher.IsActive;
            failedCount = teacher.FailedLoginCount; lockedUntil = teacher.LockedUntilUtc;
        }
        else
        {
            role = UserRole.Student; userId = student!.Id; teacherId = student.TeacherId;
            fullName = student.FullName; username = student.Username;
            passwordHash = student.PasswordHash; isActive = student.IsActive;
            failedCount = student.FailedLoginCount; lockedUntil = student.LockedUntilUtc;
        }

        if (lockedUntil is not null && lockedUntil > now)
        {
            var minutes = (int)Math.Ceiling((lockedUntil.Value - now).TotalMinutes);
            throw new AccountLockedException($"تم قفل الحساب مؤقتاً بسبب محاولات دخول خاطئة. حاول بعد {minutes} دقيقة");
        }

        if (!_passwordHasher.Verify(request.Password, passwordHash))
        {
            failedCount++;
            var lockUntil = failedCount >= MaxFailedAttempts ? now.Add(LockDuration) : lockedUntil;
            if (failedCount >= MaxFailedAttempts) failedCount = 0;
            await SaveLoginStateAsync(role, userId, failedCount, lockUntil, now, cancellationToken);
            throw new UnauthorizedAppException("اسم المستخدم أو كلمة المرور غير صحيحة");
        }

        if (!isActive)
            throw new UnauthorizedAppException("الحساب موقوف. تواصل مع الإدارة");

        await SaveLoginStateAsync(role, userId, 0, null, now, cancellationToken);

        // One live session per user: a new login kills the previous device's session.
        var created = await _sessions.CreateAsync(role, userId, teacherId, cancellationToken);

        return new LoginResult(new UserDto(userId, username, fullName, role.ToString()), created.Token, created.CsrfToken);
    }

    private async Task SaveLoginStateAsync(UserRole role, Guid userId, int failedCount, DateTime? lockedUntil, DateTime now, CancellationToken cancellationToken)
    {
        switch (role)
        {
            case UserRole.Admin:
                var admin = await _admins.GetByIdAsync(userId, cancellationToken);
                if (admin is not null) { admin.FailedLoginCount = failedCount; admin.LockedUntilUtc = lockedUntil; await _admins.UpdateAsync(admin, cancellationToken); }
                break;
            case UserRole.Teacher:
                var teacher = await _teachers.GetByIdAsync(userId, cancellationToken);
                if (teacher is not null) { teacher.FailedLoginCount = failedCount; teacher.LockedUntilUtc = lockedUntil; teacher.LastLoginAt = now; await _teachers.UpdateAsync(teacher, cancellationToken); }
                break;
            default:
                var student = await _students.GetByIdAsync(userId, cancellationToken);
                if (student is not null) { student.FailedLoginCount = failedCount; student.LockedUntilUtc = lockedUntil; student.LastLoginAt = now; await _students.UpdateAsync(student, cancellationToken); }
                break;
        }
    }
}
