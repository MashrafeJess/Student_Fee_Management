using Business.Dtos;
using Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers;

[Route("payments")]
public class PaymentsController : ApiControllerBase
{
    private readonly IPaymentService _payments;

    public PaymentsController(IPaymentService payments) => _payments = payments;

    [HttpPost("{paymentId:long}/reversal")]
    public async Task<ActionResult<ReversalDto>> Reverse(
        long paymentId,
        [FromBody] ReversePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (request is not null && string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            request.IdempotencyKey = idempotencyKey;
        }

        return FromResult(await _payments.ReverseAsync(paymentId, request!, cancellationToken));
    }
}
