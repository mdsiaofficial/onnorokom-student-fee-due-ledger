using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Contracts.Requests;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Infrastructure.Persistence;

namespace StudentFeeLedger.Api.Application.Services;

public interface IStudentService
{
    Task<StudentDetailResponse> AdmitAsync(CreateStudentRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<StudentListItem>> ListAsync(string? search, string? name, string? mobile, Guid? branchId, Guid? programId, int limit, CancellationToken cancellationToken);
    Task<StudentDetailResponse> GetAsync(Guid studentId, CancellationToken cancellationToken);
}

public class StudentService : IStudentService
{
    private const int MaxSearchLength = 100;

    private readonly AppDbContext _context;

    public StudentService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<StudentDetailResponse> AdmitAsync(CreateStudentRequest request, CancellationToken cancellationToken)
    {
        if (!await _context.Branches.AnyAsync(b => b.Id == request.BranchId, cancellationToken))
        {
            throw ProblemException.NotFound("BRANCH_NOT_FOUND", $"Branch with ID '{request.BranchId}' was not found.");
        }

        if (!await _context.Programs.AnyAsync(p => p.Id == request.ProgramId, cancellationToken))
        {
            throw ProblemException.NotFound("PROGRAM_NOT_FOUND", $"Program with ID '{request.ProgramId}' was not found.");
        }

        var courseIds = request.CourseIds!;
        var courses = await _context.Courses.AsNoTracking()
            .Where(c => courseIds.Contains(c.Id))
            .OrderBy(c => c.CreatedAt).ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

        if (courses.Count != courseIds.Count)
        {
            var missing = courseIds.First(id => courses.All(c => c.Id != id));
            throw ProblemException.NotFound("COURSE_NOT_FOUND", $"Course with ID '{missing}' was not found.");
        }

        var foreign = courses.FirstOrDefault(c => c.ProgramId != request.ProgramId);
        if (foreign is not null)
        {
            throw ProblemException.Unprocessable("COURSE_NOT_IN_PROGRAM", $"Course '{foreign.Name}' does not belong to the selected program.");
        }

        var fees = courses.Select(c => c.CurrentFee).ToList();
        var totalFee = fees.Sum();
        var discount = FeeCalculator.Discount(totalFee, request.DiscountPercent);
        var shares = FeeCalculator.SplitDiscount(fees, discount);

        var student = new Student
        {
            Id = Guid.CreateVersion7(),
            BranchId = request.BranchId,
            ProgramId = request.ProgramId,
            Name = request.Name!.Trim(),
            Mobile = request.Mobile!.Trim(),
            DiscountPercent = request.DiscountPercent,
            TotalFee = totalFee,
            DiscountAmount = discount,
            TotalPayable = totalFee - discount,
            CreatedAt = DateTimeOffset.UtcNow,
            Courses = courses.Select((c, i) => new StudentCourse
            {
                CourseId = c.Id,
                FeeAtAdmission = c.CurrentFee,
                DiscountShare = shares[i]
            }).ToList()
        };

        _context.Students.Add(student);
        await _context.SaveChangesAsync(cancellationToken);
        _context.ChangeTracker.Clear();
        return await GetAsync(student.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<StudentListItem>> ListAsync(string? search, string? name, string? mobile, Guid? branchId, Guid? programId, int limit, CancellationToken cancellationToken)
    {
        var query = _context.Students.AsNoTracking().AsQueryable();

        if (branchId is not null)
        {
            query = query.Where(s => s.BranchId == branchId);
        }

        if (programId is not null)
        {
            query = query.Where(s => s.ProgramId == programId);
        }

        var searchPattern = SearchPattern(search, "search");
        if (searchPattern is not null)
        {
            query = query.Where(s => EF.Functions.ILike(s.Name, searchPattern) || EF.Functions.ILike(s.Mobile, searchPattern));
        }

        var namePattern = SearchPattern(name, "name");
        if (namePattern is not null)
        {
            query = query.Where(s => EF.Functions.ILike(s.Name, namePattern));
        }

        var mobilePattern = SearchPattern(mobile, "mobile");
        if (mobilePattern is not null)
        {
            query = query.Where(s => EF.Functions.ILike(s.Mobile, mobilePattern));
        }

        var rows = await query
            .OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
            .Take(limit)
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.Mobile,
                Branch = new BranchRef(s.Branch!.Id, s.Branch.Name, s.Branch.Code),
                Program = new ProgramRef(s.Program!.Id, s.Program.Name),
                s.TotalPayable,
                Paid = s.Payments.Where(p => p.Reversal == null).Sum(p => (long?)p.Amount) ?? 0,
                s.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new StudentListItem(r.Id, r.Name, r.Mobile, r.Branch, r.Program, r.TotalPayable, r.Paid, r.TotalPayable - r.Paid, r.CreatedAt)).ToList();
    }

    private static string? SearchPattern(string? value, string param)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > MaxSearchLength)
        {
            throw ProblemException.BadRequest("INVALID_SEARCH", $"{param} must be at most {MaxSearchLength} characters.");
        }

        return "%" + trimmed.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
    }

    public async Task<StudentDetailResponse> GetAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var s = await _context.Students.AsNoTracking().AsSplitQuery()
            .Include(x => x.Branch)
            .Include(x => x.Program)
            .Include(x => x.Courses).ThenInclude(c => c.Course)
            .Include(x => x.Payments).ThenInclude(p => p.Branch)
            .Include(x => x.Payments).ThenInclude(p => p.Reversal).ThenInclude(r => r!.Branch)
            .FirstOrDefaultAsync(x => x.Id == studentId, cancellationToken)
            ?? throw ProblemException.NotFound("STUDENT_NOT_FOUND", $"Student with ID '{studentId}' was not found.");

        var paid = s.Payments.Where(p => p.Reversal is null).Sum(p => p.Amount);

        return new StudentDetailResponse(
            s.Id,
            s.Name,
            s.Mobile,
            s.CreatedAt,
            Ref(s.Branch!),
            new ProgramRef(s.Program!.Id, s.Program.Name),
            s.Courses.OrderBy(c => c.Course!.CreatedAt).ThenBy(c => c.Course!.Name)
                .Select(c => new StudentCourseResponse(c.CourseId, c.Course!.Name, c.FeeAtAdmission, c.DiscountShare, c.FeeAtAdmission - c.DiscountShare))
                .ToList(),
            new StudentTotals(s.TotalFee, s.DiscountPercent, s.DiscountAmount, s.TotalPayable, paid, s.TotalPayable - paid),
            s.Payments.OrderByDescending(p => p.ReceivedAt).ThenByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
                .Select(p => new PaymentItem(
                    p.Id,
                    p.ReceiptNo,
                    p.Amount,
                    Ref(p.Branch!),
                    p.ReceivedAt,
                    p.CreatedAt,
                    p.Reversal is null ? null : new ReversalInfo(p.Reversal.Id, p.Reversal.ReceiptNo, p.Reversal.Reason, p.Reversal.ReversedAt, Ref(p.Reversal.Branch!))))
                .ToList());
    }

    private static BranchRef Ref(Branch b) => new(b.Id, b.Name, b.Code);
}
