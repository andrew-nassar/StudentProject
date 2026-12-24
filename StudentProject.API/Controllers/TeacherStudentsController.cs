using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentProject.API.Common;
using StudentProject.Application.DTOs;
using StudentProject.Application.TeacherStudents;

namespace StudentProject.API.Controllers;

public sealed record CreateStudentRequest(string FullName, string Username, string Password, string Grade);
public sealed record UpdateStudentRequest(string FullName, string Grade);
public sealed record ConfirmRequest(bool Confirm);
public sealed record PromoteGradeRequest(string TargetGrade);

[Route("api/v1/teacher")]
[Authorize(Roles = "Teacher")]
public sealed class TeacherStudentsController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public TeacherStudentsController(IMediator mediator) => _mediator = mediator;

    private Guid TeacherId => CurrentUserAccessor.Get(HttpContext).TeacherId
        ?? throw new InvalidOperationException("Teacher claim missing.");

    [HttpGet("students")]
    public async Task<IActionResult> ListStudents([FromQuery] string? grade, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await _mediator.Send(new GetTeacherStudentsQuery(TeacherId, grade, search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100)), cancellationToken);
        return Success(result);
    }

    [HttpGet("grades")]
    public async Task<IActionResult> ListGrades(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetGradesQuery(TeacherId), cancellationToken);
        return Success(result);
    }

    [HttpPost("students")]
    [ProducesResponseType(typeof(ApiResponse<StudentDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateStudent([FromBody] CreateStudentRequest request, CancellationToken cancellationToken)
    {
        var student = await _mediator.Send(new CreateStudentCommand(TeacherId, request.FullName, request.Username, request.Password, request.Grade), cancellationToken);
        return Created($"/api/v1/teacher/students/{student.Id}", student, "تم إنشاء حساب الطالب بنجاح");
    }

    [HttpPut("students/{id:guid}")]
    public async Task<IActionResult> UpdateStudent(Guid id, [FromBody] UpdateStudentRequest request, CancellationToken cancellationToken)
    {
        var student = await _mediator.Send(new UpdateStudentCommand(TeacherId, id, request.FullName, request.Grade), cancellationToken);
        return Success(student, "تم تحديث الطالب بنجاح");
    }

    [HttpPatch("students/{id:guid}/status")]
    public async Task<IActionResult> SetStudentStatus(Guid id, [FromBody] SetStatusRequest request, CancellationToken cancellationToken)
    {
        var student = await _mediator.Send(new SetStudentStatusCommand(TeacherId, id, request.IsActive), cancellationToken);
        return Success(student, request.IsActive ? "تم تفعيل الطالب" : "تم إيقاف الطالب وإنهاء جلساته");
    }

    [HttpPut("students/{id:guid}/password")]
    public async Task<IActionResult> SetStudentPassword(Guid id, [FromBody] SetPasswordRequest request, CancellationToken cancellationToken)
    {
        var student = await _mediator.Send(new SetStudentPasswordCommand(TeacherId, id, request.NewPassword), cancellationToken);
        return Success(student, "تم تغيير كلمة سر الطالب وإنهاء كل جلساته");
    }

    [HttpDelete("students/{id:guid}")]
    public async Task<IActionResult> DeleteStudent(Guid id, [FromBody] ConfirmRequest? request, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteStudentCommand(TeacherId, id, request?.Confirm ?? false), cancellationToken);
        return Success<object?>(null, "تم حذف الطالب نهائياً");
    }

    [HttpPost("grades/{grade}/promote")]
    public async Task<IActionResult> PromoteGrade(string grade, [FromBody] PromoteGradeRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new PromoteGradeCommand(TeacherId, grade, request.TargetGrade), cancellationToken);
        return Success(result, $"تم ترحيل {result.MovedCount} طالب");
    }

    [HttpPost("grades/{grade}/deactivate")]
    public async Task<IActionResult> DeactivateGrade(string grade, [FromBody] ConfirmRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new DeactivateGradeCommand(TeacherId, grade, request.Confirm), cancellationToken);
        return Success(result, $"تم إيقاف {result.StudentsDeactivated} طالب وإنهاء جلساتهم");
    }
}
