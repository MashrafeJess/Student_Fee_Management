using Business.Common;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected ActionResult<T> FromResult<T>(ServiceResult<T> result)
    {
        if (result.IsSuccess)
        {
            return Ok(result.Value);
        }

        return Problem(result);
    }

    protected ActionResult<T> Problem<T>(ServiceResult<T> result)
    {
        var status = result.Error switch
        {
            ServiceError.Validation => StatusCodes.Status400BadRequest,
            ServiceError.NotFound => StatusCodes.Status404NotFound,
            ServiceError.Conflict => StatusCodes.Status409Conflict,
            ServiceError.Unprocessable => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status400BadRequest
        };

        return StatusCode(status, new ProblemDetails
        {
            Status = status,
            Title = TitleFor(result.Error),
            Detail = result.Message
        });
    }

    private static string TitleFor(ServiceError error) => error switch
    {
        ServiceError.Validation => "Invalid request",
        ServiceError.NotFound => "Not found",
        ServiceError.Conflict => "Conflict",
        ServiceError.Unprocessable => "Cannot be processed",
        _ => "Request failed"
    };
}
