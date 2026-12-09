using Business.Common;
using Business.Dtos;

namespace Business.Interfaces;

public interface IPaymentService
{
    Task<ServiceResult<PaymentDto>> TakePaymentAsync(
        long studentId,
        TakePaymentRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ReversalDto>> ReverseAsync(
        long paymentId,
        ReversePaymentRequest request,
        CancellationToken cancellationToken = default);
}
