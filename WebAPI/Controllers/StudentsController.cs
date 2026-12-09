using Business.Dtos;
using Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers;

[Route("students")]
public class StudentsController : ApiControllerBase
{
    private readonly IStudentService _students;
    private readonly IPaymentService _payments;

    public StudentsController(IStudentService students, IPaymentService payments)
    {
        _students = students;
        _payments = payments;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StudentListItemDto>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] long? branchId,
        CancellationToken cancellationToken)
    {
        return Ok(await _students.GetAllAsync(search, branchId, cancellationToken));
    }

    [HttpGet("{studentId:long}")]
    public async Task<ActionResult<StudentDetailsDto>> GetById(long studentId, CancellationToken cancellationToken)
    {
        return FromResult(await _students.GetByIdAsync(studentId, cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<StudentDetailsDto>> Enroll(
        [FromBody] EnrollStudentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _students.EnrollAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            return Problem(result);
        }

        return CreatedAtAction(nameof(GetById), new { studentId = result.Value!.Id }, result.Value);
    }

    [HttpPost("{studentId:long}/payments")]
    public async Task<ActionResult<PaymentDto>> TakePayment(
        long studentId,
        [FromBody] TakePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (request is not null && string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            request.IdempotencyKey = idempotencyKey;
        }

        var result = await _payments.TakePaymentAsync(studentId, request!, cancellationToken);

        if (!result.IsSuccess)
        {
            return Problem(result);
        }

        return CreatedAtAction(nameof(GetById), new { studentId }, result.Value);
    }
}
