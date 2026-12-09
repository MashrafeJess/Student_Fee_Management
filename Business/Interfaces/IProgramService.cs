using Business.Common;
using Business.Dtos;

namespace Business.Interfaces;

public interface IProgramService
{
    Task<IReadOnlyList<ProgramDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<ServiceResult<ProgramDto>> CreateAsync(
        CreateProgramRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CourseDto>> UpdateCourseFeeAsync(
        long courseId,
        UpdateCourseFeeRequest request,
        CancellationToken cancellationToken = default);
}
