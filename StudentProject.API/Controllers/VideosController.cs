using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentProject.Application.Videos.Queries.GetVideos;
using StudentProject.Application.Videos.Queries.GetVideoById;
using StudentProject.Application.DTOs;
using StudentProject.Application.Pagination;

namespace StudentProject.API.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    [Authorize]
    public class VideosController : ControllerBase
    {
        private readonly IMediator _mediator;

        public VideosController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<PagedResult<VideoDto>>> GetVideos([FromQuery] PaginationParams paginationParams)
        {
            var query = new GetVideosQuery(paginationParams);
            var result = await _mediator.Send(query);

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [AllowAnonymous]
        public async Task<ActionResult<VideoDto>> GetVideoById(Guid id)
        {
            var query = new GetVideoByIdQuery(id);
            var result = await _mediator.Send(query);

            if (result == null)
                return NotFound();

            return Ok(result);
        }
    }
}