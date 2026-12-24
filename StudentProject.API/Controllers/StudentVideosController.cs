using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentProject.API.Common;
using StudentProject.Application.Common.Exceptions;
using StudentProject.Application.StudentVideos;

namespace StudentProject.API.Controllers;

[Route("api/v1/student/videos")]
[Authorize(Roles = "Student")]
public sealed class StudentVideosController : ApiControllerBase
{
    private readonly IMediator _mediator;
    public StudentVideosController(IMediator mediator) => _mediator = mediator;

    private (Guid TeacherId, Guid GradeId) Scope()
    {
        var current = CurrentUserAccessor.Get(HttpContext);
        if (current.TeacherId is null || current.GradeId is null)
            throw new ForbiddenAppException("بيانات جلسة الطالب غير مكتملة");
        return (current.TeacherId.Value, current.GradeId.Value);
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var (teacherId, gradeId) = Scope();
        var videos = await _mediator.Send(new GetStudentVideosQuery(teacherId, gradeId), cancellationToken);
        return Success(videos);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var (teacherId, gradeId) = Scope();
        var video = await _mediator.Send(new GetStudentVideoByIdQuery(teacherId, gradeId, id), cancellationToken);
        return Success(video);
    }
}
