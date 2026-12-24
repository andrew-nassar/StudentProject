using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Application.Common;

/// <summary>Usernames are unique across the whole system (admin, teachers, students).</summary>
public static class UsernameGuard
{
    public static async Task EnsureUniqueAsync(
        string username,
        IAdminUserRepository admins,
        ITeacherRepository teachers,
        IStudentRepository students,
        CancellationToken cancellationToken = default)
    {
        var normalized = UsernameRules.Normalize(username);
        if (await admins.GetByUsernameNormalizedAsync(normalized, cancellationToken) is not null ||
            await teachers.UsernameExistsAsync(normalized, null, cancellationToken) ||
            await students.UsernameExistsAsync(normalized, cancellationToken))
        {
            throw new ConflictException("اسم المستخدم مستخدم بالفعل", "USERNAME_TAKEN");
        }
    }
}
