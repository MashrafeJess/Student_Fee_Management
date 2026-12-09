using Business.Common;
using Business.Dtos;

namespace Business.Interfaces;

public interface IStudentService
{
    Task<IReadOnlyList<StudentListItemDto>> GetAllAsync(
        string? search = null,
        long? branchId = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<StudentDetailsDto>> GetByIdAsync(
        long studentId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<StudentDetailsDto>> EnrollAsync(
        EnrollStudentRequest request,
        CancellationToken cancellationToken = default);
}
