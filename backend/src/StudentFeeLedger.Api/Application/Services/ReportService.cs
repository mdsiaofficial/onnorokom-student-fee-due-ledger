using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Infrastructure.Persistence;

namespace StudentFeeLedger.Api.Application.Services;

public interface IReportService
{
    Task<CollectionReportResponse> GetCollectionsAsync(Guid branchId, DateOnly date, CancellationToken cancellationToken);
    Task<DueReportResponse> GetDueReportAsync(Guid branchId, CancellationToken cancellationToken);
}

public class ReportService : IReportService
{
    // shortcut: fixed UTC+6 instead of a tz database lookup; Bangladesh has had no DST since 2009, revisit if that changes.
    private static readonly TimeSpan DhakaOffset = TimeSpan.FromHours(6);

    private readonly AppDbContext _context;

    public ReportService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<CollectionReportResponse> GetCollectionsAsync(Guid branchId, DateOnly date, CancellationToken cancellationToken)
    {
        var branch = await GetBranchAsync(branchId, cancellationToken);

        var start = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), DhakaOffset).ToUniversalTime();
        var end = start.AddDays(1);

        var payments = await _context.Payments.AsNoTracking()
            .Where(p => p.BranchId == branchId && p.ReceivedAt >= start && p.ReceivedAt < end)
            .OrderBy(p => p.ReceivedAt).ThenBy(p => p.ReceiptNo)
            .Select(p => new CollectionPaymentRow(p.Id, p.ReceiptNo, p.StudentId, p.Student!.Name, p.Amount, p.ReceivedAt))
            .ToListAsync(cancellationToken);

        var reversals = await _context.PaymentReversals.AsNoTracking()
            .Where(r => r.BranchId == branchId && r.ReversedAt >= start && r.ReversedAt < end)
            .OrderBy(r => r.ReversedAt).ThenBy(r => r.Payment!.ReceiptNo)
            .Select(r => new CollectionReversalRow(
                r.Id, r.PaymentId, r.ReceiptNo, r.Payment!.ReceiptNo, r.Payment.StudentId, r.Payment.Student!.Name,
                r.Payment.Amount, r.Reason, r.ReversedAt, r.Payment.ReceivedAt))
            .ToListAsync(cancellationToken);

        var paymentsTotal = payments.Sum(p => p.Amount);
        var reversalsTotal = reversals.Sum(r => r.Amount);

        return new CollectionReportResponse(
            date.ToString("yyyy-MM-dd"),
            branch,
            payments,
            reversals,
            new CollectionTotals(payments.Count, paymentsTotal, reversals.Count, reversalsTotal, paymentsTotal - reversalsTotal));
    }

    public async Task<DueReportResponse> GetDueReportAsync(Guid branchId, CancellationToken cancellationToken)
    {
        var branch = await GetBranchAsync(branchId, cancellationToken);

        // shortcut: aggregates in memory over a narrow projection; move to SQL GROUP BY if one branch passes ~100k students.
        var rows = await _context.Students.AsNoTracking()
            .Where(s => s.BranchId == branchId)
            .Select(s => new
            {
                s.ProgramId,
                ProgramName = s.Program!.Name,
                s.TotalPayable,
                Paid = s.Payments.Where(p => p.Reversal == null).Sum(p => (long?)p.Amount) ?? 0
            })
            .ToListAsync(cancellationToken);

        var programs = rows
            .GroupBy(r => new { r.ProgramId, r.ProgramName })
            .Select(g => new DueReportProgramRow(
                g.Key.ProgramId, g.Key.ProgramName, g.Count(), g.Sum(r => r.TotalPayable), g.Sum(r => r.Paid), g.Sum(r => r.TotalPayable - r.Paid)))
            .OrderBy(p => p.ProgramName).ThenBy(p => p.ProgramId)
            .ToList();

        return new DueReportResponse(
            branch,
            programs,
            new DueReportTotals(programs.Sum(p => p.StudentCount), programs.Sum(p => p.TotalPayable), programs.Sum(p => p.TotalPaid), programs.Sum(p => p.TotalDue)));
    }

    private async Task<BranchRef> GetBranchAsync(Guid branchId, CancellationToken cancellationToken) =>
        await _context.Branches.AsNoTracking().Where(b => b.Id == branchId)
            .Select(b => new BranchRef(b.Id, b.Name, b.Code)).FirstOrDefaultAsync(cancellationToken)
        ?? throw ProblemException.NotFound("BRANCH_NOT_FOUND", $"Branch with ID '{branchId}' was not found.");
}
