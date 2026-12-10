using Business.Caching;
using Business.Common;
using Business.Dtos;
using Business.Interfaces;
using Database;
using Database.Context;
using Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace Business.Services;

public class PaymentService : IPaymentService
{
    private readonly FeeLedgerDbContext _db;
    private readonly ICacheStore _cache;

    public PaymentService(FeeLedgerDbContext db, ICacheStore cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<ServiceResult<PaymentDto>> TakePaymentAsync(
        long studentId,
        TakePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return ServiceResult<PaymentDto>.Fail(ServiceError.Validation, "No payment details were supplied.");
        }

        if (request.Amount <= 0)
        {
            return ServiceResult<PaymentDto>.Fail(ServiceError.Validation, "Amount must be more than zero taka.");
        }

        var receivedAt = Normalize(request.ReceivedAt) ?? DateTime.UtcNow;

        if (receivedAt > DateTime.UtcNow)
        {
            return ServiceResult<PaymentDto>.Fail(
                ServiceError.Validation,
                "The time money was received cannot be in the future.");
        }

        var branch = await _db.Branches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken);

        if (branch is null)
        {
            return ServiceResult<PaymentDto>.Fail(
                ServiceError.NotFound,
                $"Branch {request.BranchId} was not found.");
        }

        var key = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        // Serialises every payment and reversal for this student across all API instances, so the
        // checks below cannot interleave with another cashier.s request.
        await _db.Students
            .Where(s => s.Id == studentId)
            .Select(s => FeeLedgerDbContext.LockStudentLedger(s.Id))
            .FirstOrDefaultAsync(cancellationToken);

        if (key is not null)
        {
            var replay = await FindByIdempotencyKeyAsync(key, cancellationToken);

            if (replay is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return ServiceResult<PaymentDto>.Ok(replay);
            }
        }

        var student = await _db.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == studentId, cancellationToken);

        if (student is null)
        {
            return ServiceResult<PaymentDto>.Fail(ServiceError.NotFound, $"Student {studentId} was not found.");
        }

        // One conditional UPDATE: the row lock makes the due check and the write a single step,
        // so the total can never pass the payable. updated_at is maintained by a trigger.
        var accepted = await _db.Students
            .Where(s => s.Id == studentId && s.TotalPaid + request.Amount <= s.TotalPayable)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(s => s.TotalPaid, s => s.TotalPaid + request.Amount),
                cancellationToken);

        if (accepted != 1)
        {
            var due = student.TotalPayable - student.TotalPaid;

            return ServiceResult<PaymentDto>.Fail(
                ServiceError.Unprocessable,
                due <= 0
                    ? "This student has no due left; no more money can be taken."
                    : $"Amount is more than the due. At most {due} taka can be taken.");
        }

        var receiptNo = await _db.Branches
            .Where(b => b.Id == request.BranchId)
            .Select(b => FeeLedgerDbContext.NextReceiptNo(b.Id))
            .SingleAsync(cancellationToken);

        var payment = new Payment
        {
            StudentId = studentId,
            BranchId = request.BranchId,
            Amount = request.Amount,
            ReceiptNo = receiptNo,
            ReceivedAt = receivedAt,
            ReceivedOnBdDate = BdTime.ToBdDate(receivedAt),
            IsReversed = false,
            IdempotencyKey = key,
            CashierName = string.IsNullOrWhiteSpace(request.CashierName) ? null : request.CashierName.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        await InvalidateBranchReportsAsync(request.BranchId, cancellationToken);

        return ServiceResult<PaymentDto>.Ok(new PaymentDto
        {
            Id = payment.Id,
            StudentId = studentId,
            StudentName = student.Name,
            BranchId = branch.Id,
            BranchName = branch.Name,
            Amount = payment.Amount,
            ReceiptNo = payment.ReceiptNo,
            ReceivedAt = payment.ReceivedAt,
            IsReversed = false,
            CashierName = payment.CashierName
        });
    }

    public async Task<ServiceResult<ReversalDto>> ReverseAsync(
        long paymentId,
        ReversePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return ServiceResult<ReversalDto>.Fail(ServiceError.Validation, "No reversal details were supplied.");
        }

        var reason = (request.Reason ?? string.Empty).Trim();

        if (reason.Length == 0)
        {
            return ServiceResult<ReversalDto>.Fail(ServiceError.Validation, "A reason for the reversal is required.");
        }

        if (reason.Length > 500)
        {
            return ServiceResult<ReversalDto>.Fail(
                ServiceError.Validation,
                "The reason cannot be longer than 500 characters.");
        }

        var key = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();

        var target = await _db.Payments
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

        if (target is null)
        {
            return ServiceResult<ReversalDto>.Fail(ServiceError.NotFound, $"Payment {paymentId} was not found.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        await _db.Students
            .Where(s => s.Id == target.StudentId)
            .Select(s => FeeLedgerDbContext.LockStudentLedger(s.Id))
            .FirstOrDefaultAsync(cancellationToken);

        if (key is not null)
        {
            var replay = await FindReversalByIdempotencyKeyAsync(key, cancellationToken);

            if (replay is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return ServiceResult<ReversalDto>.Ok(replay);
            }
        }

        var payment = await _db.Payments
            .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

        if (payment is null)
        {
            return ServiceResult<ReversalDto>.Fail(ServiceError.NotFound, $"Payment {paymentId} was not found.");
        }

        if (payment.IsReversed)
        {
            return ServiceResult<ReversalDto>.Fail(
                ServiceError.Conflict,
                $"Receipt {payment.ReceiptNo} has already been reversed.");
        }

        var reversal = new PaymentReversal
        {
            PaymentId = payment.Id,
            StudentId = payment.StudentId,
            BranchId = payment.BranchId,
            Amount = payment.Amount,
            Reason = reason,
            ReversedAt = DateTime.UtcNow,
            ReversedOnBdDate = BdTime.ToBdDate(DateTime.UtcNow),
            IdempotencyKey = key,
            ReversedBy = string.IsNullOrWhiteSpace(request.ReversedBy) ? null : request.ReversedBy.Trim()
        };

        _db.PaymentReversals.Add(reversal);
        await _db.SaveChangesAsync(cancellationToken);

        payment.IsReversed = true;
        await _db.SaveChangesAsync(cancellationToken);

        var released = await _db.Students
            .Where(s => s.Id == payment.StudentId && s.TotalPaid >= payment.Amount)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(s => s.TotalPaid, s => s.TotalPaid - payment.Amount),
                cancellationToken);

        if (released != 1)
        {
            await transaction.RollbackAsync(cancellationToken);

            return ServiceResult<ReversalDto>.Fail(
                ServiceError.Conflict,
                "The student's paid total could not be adjusted; nothing was changed.");
        }

        await transaction.CommitAsync(cancellationToken);

        await InvalidateBranchReportsAsync(payment.BranchId, cancellationToken);

        var branchName = await _db.Branches
            .AsNoTracking()
            .Where(b => b.Id == payment.BranchId)
            .Select(b => b.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return ServiceResult<ReversalDto>.Ok(new ReversalDto
        {
            Id = reversal.Id,
            PaymentId = payment.Id,
            ReceiptNo = payment.ReceiptNo,
            BranchId = payment.BranchId,
            BranchName = branchName,
            Amount = reversal.Amount,
            Reason = reversal.Reason,
            ReversedAt = reversal.ReversedAt,
            ReversedBy = reversal.ReversedBy
        });
    }

    // Cached reports are only ever dropped after the money is committed, so a reader can see an
    // old report but never one that counts a payment the database rolled back.
    private async Task InvalidateBranchReportsAsync(long branchId, CancellationToken cancellationToken)
    {
        await _cache.RemoveAsync(
            [CacheKeys.CollectionGroup(branchId), CacheKeys.DuesGroup(branchId)],
            cancellationToken);
    }

    private async Task<PaymentDto?> FindByIdempotencyKeyAsync(string key, CancellationToken cancellationToken) =>
        await _db.Payments
            .AsNoTracking()
            .Where(p => p.IdempotencyKey == key)
            .Select(p => new PaymentDto
            {
                Id = p.Id,
                StudentId = p.StudentId,
                StudentName = p.Student!.Name,
                BranchId = p.BranchId,
                BranchName = p.Branch!.Name,
                Amount = p.Amount,
                ReceiptNo = p.ReceiptNo,
                ReceivedAt = p.ReceivedAt,
                IsReversed = p.IsReversed,
                CashierName = p.CashierName
            })
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<ReversalDto?> FindReversalByIdempotencyKeyAsync(
        string key,
        CancellationToken cancellationToken) =>
        await _db.PaymentReversals
            .AsNoTracking()
            .Where(r => r.IdempotencyKey == key)
            .Select(r => new ReversalDto
            {
                Id = r.Id,
                PaymentId = r.PaymentId,
                ReceiptNo = r.Payment!.ReceiptNo,
                BranchId = r.BranchId,
                BranchName = r.Branch!.Name,
                Amount = r.Amount,
                Reason = r.Reason,
                ReversedAt = r.ReversedAt,
                ReversedBy = r.ReversedBy
            })
            .FirstOrDefaultAsync(cancellationToken);

    private static DateTime? Normalize(DateTime? value)
    {
        if (!value.HasValue)
        {
            return null;
        }

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }
}
