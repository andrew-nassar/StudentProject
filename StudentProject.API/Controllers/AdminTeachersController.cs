using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentProject.API.Common;
using StudentProject.Application.Admin;
using StudentProject.Application.DTOs;

namespace StudentProject.API.Controllers;

public sealed record CreateTeacherRequest(string FullName, string Username, string Password);
public sealed record SetStatusRequest(bool IsActive);
public sealed record SetPasswordRequest(string NewPassword);

[Route("api/v1/admin/teachers")]
[Authorize(Roles = "Admin")]
public sealed class AdminTeachersController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public AdminTeachersController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<StudentProject.Application.Common.Models.PagedResult<TeacherDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await _mediator.Send(new GetAdminTeachersQuery(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100)), cancellationToken);
        return Success(result);
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<TeacherDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateTeacherRequest request, CancellationToken cancellationToken)
    {
        var teacher = await _mediator.Send(new CreateTeacherCommand(request.FullName, request.Username, request.Password), cancellationToken);
        return Created($"/api/v1/admin/teachers/{teacher.Id}", teacher, "تم إنشاء حساب المدرس بنجاح");
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] SetStatusRequest request, CancellationToken cancellationToken)
    {
        var teacher = await _mediator.Send(new SetTeacherStatusCommand(id, request.IsActive), cancellationToken);
        return Success(teacher, request.IsActive ? "تم تفعيل حساب المدرس" : "تم إيقاف حساب المدرس وإنهاء جلساته");
    }

    [HttpPut("{id:guid}/password")]
    public async Task<IActionResult> SetPassword(Guid id, [FromBody] SetPasswordRequest request, CancellationToken cancellationToken)
    {
        var teacher = await _mediator.Send(new SetTeacherPasswordCommand(id, request.NewPassword), cancellationToken);
        return Success(teacher, "تم تغيير كلمة السر وإنهاء كل جلسات المدرس");
    }
}
