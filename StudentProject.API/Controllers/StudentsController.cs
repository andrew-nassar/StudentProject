using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentProject.Application.Students.Queries.GetStudents;
using StudentProject.Application.Students.Queries.GetStudentById;
using StudentProject.Application.DTOs;
using StudentProject.Application.Pagination;

namespace StudentProject.API.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    [Authorize]
    public class StudentsController : ControllerBase
    {
        private readonly IMediator _mediator;

        public StudentsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<PagedResult<StudentDto>>> GetStudents([FromQuery] PaginationParams paginationParams)
        {
            var query = new GetStudentsQuery(paginationParams);
            var result = await _mediator.Send(query);

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [AllowAnonymous]
        public async Task<ActionResult<StudentDto>> GetStudentById(Guid id)
        {
            var query = new GetStudentByIdQuery(id);
            var result = await _mediator.Send(query);

            if (result == null)
                return NotFound();

            return Ok(result);
        }
    }
}