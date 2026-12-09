using Business.Common;
using Business.Dtos;
using Business.Interfaces;
using Database.Context;
using Microsoft.EntityFrameworkCore;

namespace Business.Services;

public class DueReportService : IDueReportService
{
    private readonly FeeLedgerDbContext _db;

    public DueReportService(FeeLedgerDbContext db) => _db = db;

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

        return ServiceResult<BranchDueReportDto>.Ok(new BranchDueReportDto
        {
            BranchId = branch.Id,
            BranchName = branch.Name,
            StudentCount = programs.Sum(p => p.StudentCount),
            TotalPayable = programs.Sum(p => p.TotalPayable),
            TotalPaid = programs.Sum(p => p.TotalPaid),
            TotalDue = programs.Sum(p => p.TotalDue),
            Programs = programs
        });
    }
}
