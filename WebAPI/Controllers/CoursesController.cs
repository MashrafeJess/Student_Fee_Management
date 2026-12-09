using Business.Dtos;
using Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers;

[Route("courses")]
public class CoursesController : ApiControllerBase
{
    private readonly IProgramService _programs;

    public CoursesController(IProgramService programs) => _programs = programs;

    [HttpPatch("{courseId:long}")]
    public async Task<ActionResult<CourseDto>> UpdateFee(
        long courseId,
        [FromBody] UpdateCourseFeeRequest request,
        CancellationToken cancellationToken)
    {
        return FromResult(await _programs.UpdateCourseFeeAsync(courseId, request, cancellationToken));
    }
}
