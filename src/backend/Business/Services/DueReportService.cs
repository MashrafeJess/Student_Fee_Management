using Business.Caching;
using Business.Common;
using Business.Dtos;
using Business.Interfaces;
using Database.Context;
using Microsoft.EntityFrameworkCore;

namespace Business.Services;

public class DueReportService : IDueReportService
{
    private readonly FeeLedgerDbContext _db;
    private readonly ICacheStore _cache;

    public DueReportService(FeeLedgerDbContext db, ICacheStore cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<ServiceResult<BranchDueReportDto>> GetBranchDuesAsync(
        long branchId,
        bool onlyWithDue = false,
        CancellationToken cancellationToken = default)
    {
        var branch = await _db.Branches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);

        if (branch is null)
        {
            return ServiceResult<BranchDueReportDto>.Fail(
                ServiceError.NotFound,
                $"Branch {branchId} was not found.");
        }

        var cacheGroup = CacheKeys.DuesGroup(branchId);
        var cacheField = CacheKeys.DuesField(onlyWithDue);
        var cached = await _cache.GetFromGroupAsync<BranchDueReportDto>(cacheGroup, cacheField, cancellationToken);

        if (cached is not null)
        {
            return ServiceResult<BranchDueReportDto>.Ok(cached);
        }

        var students = _db.Students
            .AsNoTracking()
            .Where(s => s.BranchId == branchId);

        if (onlyWithDue)
        {
            // Matches ix_students_branch_program_due, a partial index over exactly these rows.
            students = students.Where(s => s.TotalPaid < s.TotalPayable);
        }

        // One grouped query; the per-program figures are summed by PostgreSQL, not in memory.
        var programs = await students
            .GroupBy(s => new { s.ProgramId, ProgramName = s.Program!.Name })
            .Select(g => new ProgramDueDto
            {
                ProgramId = g.Key.ProgramId,
                ProgramName = g.Key.ProgramName,
                StudentCount = g.Count(),
                TotalPayable = g.Sum(s => s.TotalPayable),
                TotalPaid = g.Sum(s => s.TotalPaid),
                TotalDue = g.Sum(s => s.TotalPayable - s.TotalPaid)
            })
            .OrderBy(p => p.ProgramName)
            .ToListAsync(cancellationToken);

        var report = new BranchDueReportDto
        {
            BranchId = branch.Id,
            BranchName = branch.Name,
            StudentCount = programs.Sum(p => p.StudentCount),
            TotalPayable = programs.Sum(p => p.TotalPayable),
            TotalPaid = programs.Sum(p => p.TotalPaid),
            TotalDue = programs.Sum(p => p.TotalDue),
            Programs = programs
        };

        await _cache.SetInGroupAsync(cacheGroup, cacheField, report, CacheKeys.ReportTtl, cancellationToken);

        return ServiceResult<BranchDueReportDto>.Ok(report);
    }
}
