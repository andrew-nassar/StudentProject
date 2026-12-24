using System.Security.Claims;
using StudentProject.Domain.Entities;

namespace StudentProject.API.Common;

public sealed record ApiCurrentUser(Guid UserId, UserRole Role, Guid SessionId, Guid? TeacherId, Guid? GradeId, string Username);

public static class CurrentUserAccessor
{
    public const string SessionIdClaim = "sessionId";
    public const string TeacherIdClaim = "teacherId";
    public const string GradeIdClaim = "gradeId";

    public static ApiCurrentUser Get(HttpContext httpContext)
    {
        var user = httpContext.User;
        var userId = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var role = Enum.Parse<UserRole>(user.FindFirstValue(ClaimTypes.Role)!);
        var sessionId = Guid.Parse(user.FindFirstValue(SessionIdClaim)!);
        var teacherIdRaw = user.FindFirstValue(TeacherIdClaim);
        var gradeIdRaw = user.FindFirstValue(GradeIdClaim);
        return new ApiCurrentUser(
            userId,
            role,
            sessionId,
            teacherIdRaw is null ? null : Guid.Parse(teacherIdRaw),
            gradeIdRaw is null ? null : Guid.Parse(gradeIdRaw),
            user.FindFirstValue(ClaimTypes.Name) ?? "");
    }
}
