using Business.Common;
using Business.Dtos;
using Business.Interfaces;
using Database.Context;
using Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace Business.Services;

public class BranchService : IBranchService
{
    private const int MaxNameLength = 200;

    private readonly FeeLedgerDbContext _db;

    public BranchService(FeeLedgerDbContext db) => _db = db;

    public async Task<IReadOnlyList<BranchDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Branches
            .AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new BranchDto
            {
                Id = b.Id,
                Code = b.Code,
                Name = b.Name,
                IsActive = b.IsActive,
                CreatedAt = b.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceResult<BranchDto>> CreateAsync(
        CreateBranchRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return ServiceResult<BranchDto>.Fail(ServiceError.Validation, "No branch details were supplied.");
        }

        var name = (request.Name ?? string.Empty).Trim();

        if (name.Length == 0)
        {
            return ServiceResult<BranchDto>.Fail(ServiceError.Validation, "Branch name is required.");
        }

        if (name.Length > MaxNameLength)
        {
            return ServiceResult<BranchDto>.Fail(
                ServiceError.Validation,
                $"Branch name cannot be longer than {MaxNameLength} characters.");
        }

        var nameTaken = await _db.Branches
            .AnyAsync(b => b.Name.ToLower() == name.ToLower(), cancellationToken);

        if (nameTaken)
        {
            return ServiceResult<BranchDto>.Fail(ServiceError.Conflict, $"A branch named '{name}' already exists.");
        }

        var branch = new Branch
        {
            Name = name,
            IsActive = true,
            CreatedBy = request.CreatedBy,
            UpdatedBy = request.CreatedBy
        };

        _db.Branches.Add(branch);
        await _db.SaveChangesAsync(cancellationToken);

        return ServiceResult<BranchDto>.Ok(new BranchDto
        {
            Id = branch.Id,
            Code = branch.Code,
            Name = branch.Name,
            IsActive = branch.IsActive,
            CreatedAt = branch.CreatedAt
        });
    }
}
