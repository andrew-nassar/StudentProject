using Microsoft.AspNetCore.Mvc;

namespace StudentProject.API.Common;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult Success<T>(T data, string message = "OK", int statusCode = 200) =>
        new ObjectResult(ApiResponses.Success(data, message)) { StatusCode = statusCode };

    protected IActionResult Created<T>(string location, T data, string message = "تم الإنشاء بنجاح")
    {
        var result = new ObjectResult(ApiResponses.Success(data, message)) { StatusCode = StatusCodes.Status201Created };
        Response.Headers.Location = location;
        return result;
    }
}
