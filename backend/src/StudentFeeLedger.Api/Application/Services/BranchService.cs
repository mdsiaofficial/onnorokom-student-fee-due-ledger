using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentFeeLedger.Api.Contracts.Requests;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Infrastructure.Caching;
using StudentFeeLedger.Api.Infrastructure.Persistence;

namespace StudentFeeLedger.Api.Application.Services;

public interface IBranchService
{
    Task<BranchResponse> CreateAsync(CreateBranchRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<BranchResponse>> ListAsync(CancellationToken cancellationToken);
}

public class BranchService : IBranchService
{
    // Serialises branch creation across every app instance so code assignment cannot race.
    private const long BranchCreateLockId = 5190283746102938475L;
    private const int MaxBranchCode = 999;

    private readonly AppDbContext _context;
    private readonly CatalogCache _cache;

    public BranchService(AppDbContext context, CatalogCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<BranchResponse> CreateAsync(CreateBranchRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name!.Trim();

        Branch branch;
        await using (var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken))
        {
            await _context.ScalarAsync<object>("SELECT pg_advisory_xact_lock(@p0)", cancellationToken, BranchCreateLockId);

            var lowered = name.ToLower();
            if (await _context.Branches.AnyAsync(b => b.Name.ToLower() == lowered, cancellationToken))
            {
                throw ProblemException.Conflict("BRANCH_NAME_EXISTS", $"A branch named '{name}' already exists.");
            }

            var code = await _context.ScalarAsync<int?>(
                @"SELECT g FROM generate_series(1, @p0) AS g
                  WHERE NOT EXISTS (SELECT 1 FROM branches WHERE code = g) ORDER BY g LIMIT 1",
                cancellationToken, MaxBranchCode);
            if (code is null)
            {
                throw ProblemException.Unprocessable("BRANCH_LIMIT_REACHED", $"At most {MaxBranchCode} branches are supported (3-digit receipt prefix).");
            }

            branch = new Branch { Id = Guid.CreateVersion7(), Name = name, Code = (short)code.Value, CreatedAt = DateTimeOffset.UtcNow };
            _context.Branches.Add(branch);
            _context.BranchReceiptCounters.Add(new BranchReceiptCounter { BranchId = branch.Id, LastSeq = 0 });

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (RawSql.AsPostgres(ex)?.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                throw ProblemException.Conflict("BRANCH_NAME_EXISTS", $"A branch named '{name}' already exists.");
            }

            await tx.CommitAsync(cancellationToken);
        }

        await _cache.InvalidateAsync(CatalogCache.BranchesKey);
        return ToResponse(branch);
    }

    public Task<IReadOnlyList<BranchResponse>> ListAsync(CancellationToken cancellationToken) =>
        _cache.GetOrCreateAsync<IReadOnlyList<BranchResponse>>(CatalogCache.BranchesKey, async () =>
            await _context.Branches.AsNoTracking()
                .OrderBy(b => b.Name).ThenBy(b => b.Code)
                .Select(b => new BranchResponse(b.Id, b.Name, b.Code, b.CreatedAt))
                .ToListAsync(cancellationToken), cancellationToken);

    private static BranchResponse ToResponse(Branch b) => new(b.Id, b.Name, b.Code, b.CreatedAt);
}
