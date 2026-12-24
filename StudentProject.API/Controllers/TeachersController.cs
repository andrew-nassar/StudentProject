using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentProject.Application.Teachers.Queries.GetTeachers;
using StudentProject.Application.Teachers.Queries.GetTeacherById;
using StudentProject.Application.DTOs;
using StudentProject.Application.Pagination;

namespace StudentProject.API.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    [Authorize]
    public class TeachersController : ControllerBase
    {
        private readonly IMediator _mediator;

        public TeachersController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<PagedResult<TeacherDto>>> GetTeachers([FromQuery] PaginationParams paginationParams)
        {
            var query = new GetTeachersQuery(paginationParams);
            var result = await _mediator.Send(query);

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [AllowAnonymous]
        public async Task<ActionResult<TeacherDto>> GetTeacherById(Guid id)
        {
            var query = new GetTeacherByIdQuery(id);
            var result = await _mediator.Send(query);

            if (result == null)
                return NotFound();

            return Ok(result);
        }
    }
}