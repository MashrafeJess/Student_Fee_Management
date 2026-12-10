using Business.Caching;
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
    private readonly ICacheStore _cache;

    public BranchService(FeeLedgerDbContext db, ICacheStore cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<IReadOnlyList<BranchDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var cached = await _cache.GetAsync<List<BranchDto>>(CacheKeys.Branches, cancellationToken);

        if (cached is not null)
        {
            return cached;
        }

        var branches = await _db.Branches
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

        await _cache.SetAsync(CacheKeys.Branches, branches, CacheKeys.ReferenceDataTtl, cancellationToken);

        return branches;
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

        await _cache.RemoveAsync(CacheKeys.Branches, cancellationToken);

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
