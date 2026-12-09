using Business.Dtos;
using Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers;

[Route("branches")]
public class BranchesController : ApiControllerBase
{
    private readonly IBranchService _branches;
    private readonly ICollectionService _collections;

    public BranchesController(IBranchService branches, ICollectionService collections)
    {
        _branches = branches;
        _collections = collections;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BranchDto>>> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await _branches.GetAllAsync(cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<BranchDto>> Create(
        [FromBody] CreateBranchRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _branches.CreateAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            return Problem(result);
        }

        return CreatedAtAction(nameof(GetAll), new { id = result.Value!.Id }, result.Value);
    }

    [HttpGet("{branchId:long}/collections")]
    public async Task<ActionResult<DailyCollectionDto>> GetCollections(
        long branchId,
        [FromQuery] string? date,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(date))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid request",
                Detail = "A date is required, in YYYY-MM-DD format."
            });
        }

        if (!DateOnly.TryParseExact(date.Trim(), "yyyy-MM-dd", out var parsed))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid request",
                Detail = $"'{date}' is not a valid date. Use YYYY-MM-DD."
            });
        }

        return FromResult(await _collections.GetDailyAsync(branchId, parsed, cancellationToken));
    }
}
