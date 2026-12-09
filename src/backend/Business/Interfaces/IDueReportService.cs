using Business.Common;
using Business.Dtos;

namespace Business.Interfaces;

public interface IDueReportService
{
    Task<ServiceResult<BranchDueReportDto>> GetBranchDuesAsync(
        long branchId,
        bool onlyWithDue = false,
        CancellationToken cancellationToken = default);
}
