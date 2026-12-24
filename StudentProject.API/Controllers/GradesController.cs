using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentProject.API.Common;
using StudentProject.Domain.ValueObjects;

namespace StudentProject.API.Controllers;

[Route("api/v1/grades")]
[Authorize]
public sealed class GradesController : ApiControllerBase
{
    [HttpGet]
    public IActionResult List() =>
        Success(GradeCatalog.All.Select(name => new { name }).ToList());
}
