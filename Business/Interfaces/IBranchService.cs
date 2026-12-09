using Business.Common;
using Business.Dtos;

namespace Business.Interfaces;

public interface IBranchService
{
    Task<IReadOnlyList<BranchDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<ServiceResult<BranchDto>> CreateAsync(
        CreateBranchRequest request,
        CancellationToken cancellationToken = default);
}
