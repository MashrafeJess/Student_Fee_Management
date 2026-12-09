using Business.Common;
using Business.Dtos;

namespace Business.Interfaces;

public interface ICollectionService
{
    Task<ServiceResult<DailyCollectionDto>> GetDailyAsync(
        long branchId,
        DateOnly date,
        CancellationToken cancellationToken = default);
}
