using Business.Caching;
using Business.Common;
using Business.Dtos;
using Business.Interfaces;
using Database.Context;
using Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace Business.Services;

public class ProgramService(FeeLedgerDbContext db, ICacheStore cache) : IProgramService
{
    private const int MaxNameLength = 200;

    private readonly FeeLedgerDbContext _db = db;
    private readonly ICacheStore _cache = cache;

    public async Task<IReadOnlyList<ProgramDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var cached = await _cache.GetAsync<List<ProgramDto>>(CacheKeys.Programs, cancellationToken);

        if (cached is not null)
        {
            return cached;
        }

        var programs = await _db.Programs
            .AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new ProgramDto
            {
                Id = p.Id,
                Name = p.Name,
                IsActive = p.IsActive,
                Courses = p.Courses
                    .OrderBy(c => c.Name)
                    .Select(c => new CourseDto
                    {
                        Id = c.Id,
                        ProgramId = c.ProgramId,
                        Name = c.Name,
                        Fee = c.Fee
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        await _cache.SetAsync(CacheKeys.Programs, programs, CacheKeys.ReferenceDataTtl, cancellationToken);

        return programs;
    }

    public async Task<ServiceResult<ProgramDto>> CreateAsync(
        CreateProgramRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return ServiceResult<ProgramDto>.Fail(ServiceError.Validation, "No program details were supplied.");
        }

        var name = (request.Name ?? string.Empty).Trim();

        if (name.Length == 0)
        {
            return ServiceResult<ProgramDto>.Fail(ServiceError.Validation, "Program name is required.");
        }

        if (name.Length > MaxNameLength)
        {
            return ServiceResult<ProgramDto>.Fail(
                ServiceError.Validation,
                $"Program name cannot be longer than {MaxNameLength} characters.");
        }

        if (request.Courses is null || request.Courses.Count == 0)
        {
            return ServiceResult<ProgramDto>.Fail(
                ServiceError.Validation,
                "A program needs at least one course.");
        }

        var courses = new List<Course>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var course in request.Courses)
        {
            var courseName = (course.Name ?? string.Empty).Trim();

            if (courseName.Length == 0)
            {
                return ServiceResult<ProgramDto>.Fail(ServiceError.Validation, "Every course needs a name.");
            }

            if (courseName.Length > MaxNameLength)
            {
                return ServiceResult<ProgramDto>.Fail(
                    ServiceError.Validation,
                    $"Course name '{courseName}' is longer than {MaxNameLength} characters.");
            }

            if (!seenNames.Add(courseName))
            {
                return ServiceResult<ProgramDto>.Fail(
                    ServiceError.Validation,
                    $"Course '{courseName}' is listed more than once.");
            }

            if (course.Fee < 0)
            {
                return ServiceResult<ProgramDto>.Fail(
                    ServiceError.Validation,
                    $"Fee for '{courseName}' cannot be negative.");
            }

            courses.Add(new Course
            {
                Name = courseName,
                Fee = course.Fee,
                CreatedBy = request.CreatedBy,
                UpdatedBy = request.CreatedBy
            });
        }

        var nameTaken = await _db.Programs
            .AnyAsync(p => p.Name.ToLower() == name.ToLower(), cancellationToken);

        if (nameTaken)
        {
            return ServiceResult<ProgramDto>.Fail(
                ServiceError.Conflict,
                $"A program named '{name}' already exists.");
        }

        var program = new TrainingProgram
        {
            Name = name,
            IsActive = true,
            CreatedBy = request.CreatedBy,
            UpdatedBy = request.CreatedBy,
            Courses = courses
        };

        _db.Programs.Add(program);
        await _db.SaveChangesAsync(cancellationToken);

        await _cache.RemoveAsync(CacheKeys.Programs, cancellationToken);

        return ServiceResult<ProgramDto>.Ok(new ProgramDto
        {
            Id = program.Id,
            Name = program.Name,
            IsActive = program.IsActive,
            Courses = [.. program.Courses
                .OrderBy(c => c.Name)
                .Select(c => new CourseDto
                {
                    Id = c.Id,
                    ProgramId = c.ProgramId,
                    Name = c.Name,
                    Fee = c.Fee
                })]
        });
    }

    public async Task<ServiceResult<CourseDto>> UpdateCourseFeeAsync(
        long courseId,
        UpdateCourseFeeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return ServiceResult<CourseDto>.Fail(ServiceError.Validation, "No fee was supplied.");
        }

        if (request.Fee < 0)
        {
            return ServiceResult<CourseDto>.Fail(ServiceError.Validation, "Fee cannot be negative.");
        }

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, cancellationToken);

        if (course is null)
        {
            return ServiceResult<CourseDto>.Fail(ServiceError.NotFound, $"Course {courseId} was not found.");
        }

        course.Fee = request.Fee;
        course.UpdatedBy = request.UpdatedBy;
        course.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        await _cache.RemoveAsync(CacheKeys.Programs, cancellationToken);

        return ServiceResult<CourseDto>.Ok(new CourseDto
        {
            Id = course.Id,
            ProgramId = course.ProgramId,
            Name = course.Name,
            Fee = course.Fee
        });
    }
}
