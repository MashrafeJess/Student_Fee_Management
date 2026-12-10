using Business.Caching;
using Business.Common;
using Business.Dtos;
using Business.Interfaces;
using Database.Context;
using Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace Business.Services;

public class StudentService : IStudentService
{
    private const int MaxNameLength = 200;
    private const int MaxMobileLength = 20;

    private readonly FeeLedgerDbContext _db;
    private readonly ICacheStore _cache;

    public StudentService(FeeLedgerDbContext db, ICacheStore cache)
    {
        _db = db;
        _cache = cache;
    }

    public static long CalculateDiscount(long totalFee, decimal discountPercent) =>
        (long)decimal.Round(totalFee * discountPercent / 100m, 0, MidpointRounding.AwayFromZero);

    public async Task<IReadOnlyList<StudentListItemDto>> GetAllAsync(
        string? search = null,
        long? branchId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Students.AsNoTracking();

        if (branchId.HasValue)
        {
            query = query.Where(s => s.BranchId == branchId.Value);
        }

        var term = (search ?? string.Empty).Trim();

        if (term.Length > 0)
        {
            var pattern = $"%{term}%";
            query = query.Where(s =>
                EF.Functions.ILike(s.Name, pattern) || EF.Functions.ILike(s.Mobile, pattern));
        }

        return await query
            .OrderBy(s => s.Name)
            .Select(s => new StudentListItemDto
            {
                Id = s.Id,
                Name = s.Name,
                Mobile = s.Mobile,
                BranchId = s.BranchId,
                BranchName = s.Branch!.Name,
                ProgramId = s.ProgramId,
                ProgramName = s.Program!.Name,
                TotalPayable = s.TotalPayable,
                TotalPaid = s.TotalPaid,
                Due = s.TotalPayable - s.TotalPaid
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceResult<StudentDetailsDto>> GetByIdAsync(
        long studentId,
        CancellationToken cancellationToken = default)
    {
        var student = await _db.Students
            .AsNoTracking()
            .Include(s => s.Branch)
            .Include(s => s.Program)
            .Include(s => s.Courses)
            .FirstOrDefaultAsync(s => s.Id == studentId, cancellationToken);

        if (student is null)
        {
            return ServiceResult<StudentDetailsDto>.Fail(
                ServiceError.NotFound,
                $"Student {studentId} was not found.");
        }

        var payments = await _db.Payments
            .AsNoTracking()
            .Where(p => p.StudentId == studentId)
            .OrderByDescending(p => p.ReceivedAt)
            .Select(p => new PaymentDto
            {
                Id = p.Id,
                StudentId = p.StudentId,
                StudentName = student.Name,
                BranchId = p.BranchId,
                BranchName = p.Branch!.Name,
                Amount = p.Amount,
                ReceiptNo = p.ReceiptNo,
                ReceivedAt = p.ReceivedAt,
                IsReversed = p.IsReversed,
                CashierName = p.CashierName
            })
            .ToListAsync(cancellationToken);

        var reversals = await _db.PaymentReversals
            .AsNoTracking()
            .Where(r => r.StudentId == studentId)
            .OrderByDescending(r => r.ReversedAt)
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
            .ToListAsync(cancellationToken);

        return ServiceResult<StudentDetailsDto>.Ok(new StudentDetailsDto
        {
            Id = student.Id,
            Name = student.Name,
            Mobile = student.Mobile,
            BranchId = student.BranchId,
            BranchName = student.Branch?.Name ?? string.Empty,
            ProgramId = student.ProgramId,
            ProgramName = student.Program?.Name ?? string.Empty,
            DiscountPercent = student.DiscountPercent,
            TotalFee = student.TotalFee,
            DiscountAmount = student.DiscountAmount,
            TotalPayable = student.TotalPayable,
            TotalPaid = student.TotalPaid,
            Due = student.TotalPayable - student.TotalPaid,
            EnrolledAt = student.EnrolledAt,
            Courses = student.Courses
                .OrderBy(c => c.CourseName)
                .Select(c => new StudentCourseDto
                {
                    CourseId = c.CourseId,
                    CourseName = c.CourseName,
                    Fee = c.Fee
                })
                .ToList(),
            Payments = payments,
            Reversals = reversals
        });
    }

    public async Task<ServiceResult<StudentDetailsDto>> EnrollAsync(
        EnrollStudentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return ServiceResult<StudentDetailsDto>.Fail(
                ServiceError.Validation,
                "No enrolment details were supplied.");
        }

        var name = (request.Name ?? string.Empty).Trim();
        var mobile = (request.Mobile ?? string.Empty).Trim();

        if (name.Length == 0)
        {
            return Invalid("Student name is required.");
        }

        if (name.Length > MaxNameLength)
        {
            return Invalid($"Student name cannot be longer than {MaxNameLength} characters.");
        }

        if (mobile.Length == 0)
        {
            return Invalid("Mobile number is required.");
        }

        if (mobile.Length > MaxMobileLength)
        {
            return Invalid($"Mobile number cannot be longer than {MaxMobileLength} characters.");
        }

        if (request.DiscountPercent < 0 || request.DiscountPercent > 100)
        {
            return Invalid("Discount must be between 0 and 100 percent.");
        }

        if (decimal.Round(request.DiscountPercent, 2) != request.DiscountPercent)
        {
            return Invalid("Discount can have at most two decimal places.");
        }

        var courseIds = (request.CourseIds ?? new List<long>()).Distinct().ToList();

        if (courseIds.Count == 0)
        {
            return Invalid("Select at least one course.");
        }

        var branchExists = await _db.Branches.AnyAsync(b => b.Id == request.BranchId, cancellationToken);

        if (!branchExists)
        {
            return ServiceResult<StudentDetailsDto>.Fail(
                ServiceError.NotFound,
                $"Branch {request.BranchId} was not found.");
        }

        var programExists = await _db.Programs.AnyAsync(p => p.Id == request.ProgramId, cancellationToken);

        if (!programExists)
        {
            return ServiceResult<StudentDetailsDto>.Fail(
                ServiceError.NotFound,
                $"Program {request.ProgramId} was not found.");
        }

        var courses = await _db.Courses
            .AsNoTracking()
            .Where(c => courseIds.Contains(c.Id))
            .ToListAsync(cancellationToken);

        if (courses.Count != courseIds.Count)
        {
            var missing = courseIds.Except(courses.Select(c => c.Id));
            return Invalid($"Unknown course(s): {string.Join(", ", missing)}.");
        }

        var foreign = courses.Where(c => c.ProgramId != request.ProgramId).Select(c => c.Name).ToList();

        if (foreign.Count > 0)
        {
            return Invalid($"Course(s) {string.Join(", ", foreign)} do not belong to the selected program.");
        }

        var totalFee = courses.Sum(c => c.Fee);
        var discountAmount = CalculateDiscount(totalFee, request.DiscountPercent);

        var student = new Student
        {
            BranchId = request.BranchId,
            ProgramId = request.ProgramId,
            Name = name,
            Mobile = mobile,
            DiscountPercent = request.DiscountPercent,
            TotalFee = totalFee,
            DiscountAmount = discountAmount,
            TotalPayable = totalFee - discountAmount,
            TotalPaid = 0,
            EnrolledAt = DateTime.UtcNow,
            CreatedBy = request.CreatedBy,
            UpdatedBy = request.CreatedBy,
            Courses = courses
                .Select(c => new StudentCourse
                {
                    CourseId = c.Id,
                    CourseName = c.Name,
                    Fee = c.Fee
                })
                .ToList()
        };

        _db.Students.Add(student);
        await _db.SaveChangesAsync(cancellationToken);

        await _cache.RemoveAsync(CacheKeys.DuesGroup(request.BranchId), cancellationToken);

        return await GetByIdAsync(student.Id, cancellationToken);
    }

    private static ServiceResult<StudentDetailsDto> Invalid(string message) =>
        ServiceResult<StudentDetailsDto>.Fail(ServiceError.Validation, message);
}
