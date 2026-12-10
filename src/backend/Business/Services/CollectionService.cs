using Business.Caching;
using Business.Common;
using Business.Dtos;
using Business.Interfaces;
using Database.Context;
using Microsoft.EntityFrameworkCore;

namespace Business.Services;

public class CollectionService(FeeLedgerDbContext db, ICacheStore cache) : ICollectionService
{
    private readonly FeeLedgerDbContext _db = db;
    private readonly ICacheStore _cache = cache;

    public async Task<ServiceResult<DailyCollectionDto>> GetDailyAsync(
        long branchId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        var branch = await _db.Branches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);

        if (branch is null)
        {
            return ServiceResult<DailyCollectionDto>.Fail(
                ServiceError.NotFound,
                $"Branch {branchId} was not found.");
        }

        var cacheGroup = CacheKeys.CollectionGroup(branchId);
        var cacheField = CacheKeys.CollectionField(date);
        var cached = await _cache.GetFromGroupAsync<DailyCollectionDto>(cacheGroup, cacheField, cancellationToken);

        if (cached is not null)
        {
            return ServiceResult<DailyCollectionDto>.Ok(cached);
        }

        // A payment counts on the Bangladesh day it was received; a reversal counts on the day it
        // was made, against the branch that took the money. So a past day's report never changes.
        var payments = await _db.Payments
            .AsNoTracking()
            .Where(p => p.BranchId == branchId && p.ReceivedOnBdDate == date)
            .OrderBy(p => p.ReceiptNo)
            .Select(p => new PaymentDto
            {
                Id = p.Id,
                StudentId = p.StudentId,
                StudentName = p.Student!.Name,
                BranchId = p.BranchId,
                BranchName = branch.Name,
                Amount = p.Amount,
                ReceiptNo = p.ReceiptNo,
                ReceivedAt = p.ReceivedAt,
                IsReversed = p.IsReversed,
                CashierName = p.CashierName
            })
            .ToListAsync(cancellationToken);

        var reversals = await _db.PaymentReversals
            .AsNoTracking()
            .Where(r => r.BranchId == branchId && r.ReversedOnBdDate == date)
            .OrderBy(r => r.ReversedAt)
            .Select(r => new ReversalDto
            {
                Id = r.Id,
                PaymentId = r.PaymentId,
                ReceiptNo = r.Payment!.ReceiptNo,
                BranchId = r.BranchId,
                BranchName = branch.Name,
                Amount = r.Amount,
                Reason = r.Reason,
                ReversedAt = r.ReversedAt,
                ReversedBy = r.ReversedBy
            })
            .ToListAsync(cancellationToken);

        var paymentTotal = payments.Sum(p => p.Amount);
        var reversalTotal = reversals.Sum(r => r.Amount);

        var report = new DailyCollectionDto
        {
            BranchId = branch.Id,
            BranchName = branch.Name,
            Date = date,
            PaymentCount = payments.Count,
            PaymentTotal = paymentTotal,
            ReversalCount = reversals.Count,
            ReversalTotal = reversalTotal,
            NetTotal = paymentTotal - reversalTotal,
            Payments = payments,
            Reversals = reversals
        };

        await _cache.SetInGroupAsync(cacheGroup, cacheField, report, CacheKeys.ReportTtl, cancellationToken);

        return ServiceResult<DailyCollectionDto>.Ok(report);
    }
}
