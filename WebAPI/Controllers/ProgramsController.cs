using Business.Dtos;
using Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers;

[Route("programs")]
public class ProgramsController : ApiControllerBase
{
    private readonly IProgramService _programs;

    public ProgramsController(IProgramService programs) => _programs = programs;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProgramDto>>> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await _programs.GetAllAsync(cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<ProgramDto>> Create(
        [FromBody] CreateProgramRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _programs.CreateAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            return Problem(result);
        }

        return CreatedAtAction(nameof(GetAll), new { id = result.Value!.Id }, result.Value);
    }
}
