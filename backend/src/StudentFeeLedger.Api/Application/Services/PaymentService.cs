using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentFeeLedger.Api.Contracts.Requests;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Infrastructure.Persistence;

namespace StudentFeeLedger.Api.Application.Services;

public interface IPaymentService
{
    Task<PaymentResponse> CreateAsync(Guid studentId, string idempotencyKey, CreatePaymentRequest request, CancellationToken cancellationToken);
    Task<ReversalResponse> ReverseAsync(Guid paymentId, ReversePaymentRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Lock order is always: student row, then branch counter row. Every money-affecting operation on a
/// student serialises on that student's row lock, so any number of app instances stay consistent.
/// </summary>
public class PaymentService : IPaymentService
{
    private const long MaxReceiptSeq = 9_999_999;
    private const int MaxAttempts = 3;

    private readonly AppDbContext _context;

    public PaymentService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<PaymentResponse> CreateAsync(Guid studentId, string idempotencyKey, CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await TryCreateAsync(studentId, idempotencyKey, request, cancellationToken);
            }
            catch (Exception ex) when (attempt < MaxAttempts && IsRetryable(ex))
            {
                // Unique violation on the idempotency key (another instance won the race) or a deadlock /
                // serialization failure: the transaction rolled back, so retrying re-reads the winner's row.
                _context.ChangeTracker.Clear();
            }
        }
    }

    private static bool IsRetryable(Exception ex) => RawSql.AsPostgres(ex)?.SqlState is
        PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected;

    private async Task<PaymentResponse> TryCreateAsync(Guid studentId, string key, CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        var totalPayable = await _context.ScalarAsync<long?>(
            "SELECT total_payable FROM students WHERE id = @p0 FOR UPDATE", cancellationToken, studentId)
            ?? throw ProblemException.NotFound("STUDENT_NOT_FOUND", $"Student with ID '{studentId}' was not found.");

        var existing = await _context.Payments.AsNoTracking()
            .Include(p => p.Branch)
            .FirstOrDefaultAsync(p => p.IdempotencyKey == key, cancellationToken);
        if (existing is not null)
        {
            if (existing.StudentId != studentId || existing.Amount != request.Amount || existing.BranchId != request.BranchId
                || (request.ReceivedAt is { } sent && existing.ReceivedAt.UtcTicks / 10 != sent.UtcTicks / 10))
            {
                throw ProblemException.Unprocessable("IDEMPOTENCY_KEY_REUSED", "This Idempotency-Key was already used for a different payment.");
            }

            var totals = await TotalsAsync(studentId, totalPayable, cancellationToken);
            return ToResponse(existing, existing.Branch!, replayed: true, totals);
        }

        var branch = await _context.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken)
            ?? throw ProblemException.NotFound("BRANCH_NOT_FOUND", $"Branch with ID '{request.BranchId}' was not found.");

        var now = DateTimeOffset.UtcNow;
        var receivedAt = request.ReceivedAt?.ToUniversalTime() ?? now;
        if (receivedAt > now)
        {
            throw ProblemException.Unprocessable("FUTURE_RECEIVED_AT", "receivedAt cannot be in the future.");
        }

        var paidBefore = await PaidAsync(studentId, cancellationToken);
        var due = totalPayable - paidBefore;
        if (request.Amount > due)
        {
            throw ProblemException.Unprocessable("AMOUNT_EXCEEDS_DUE", $"Amount {request.Amount} exceeds the current due of {due}.");
        }

        // Same transaction as the insert: a rollback also rolls the counter back, so numbers stay gapless.
        var seq = await _context.ScalarAsync<long>(
            "UPDATE branch_receipt_counters SET last_seq = last_seq + 1 WHERE branch_id = @p0 RETURNING last_seq",
            cancellationToken, branch.Id);
        if (seq == 0)
        {
            throw new InvalidOperationException($"Receipt counter row is missing for branch {branch.Id}.");
        }

        if (seq > MaxReceiptSeq)
        {
            throw ProblemException.Unprocessable("RECEIPT_SEQUENCE_EXHAUSTED", $"Branch {branch.Name} has used all {MaxReceiptSeq} receipt numbers.");
        }

        var payment = new Payment
        {
            Id = Guid.CreateVersion7(),
            StudentId = studentId,
            BranchId = branch.Id,
            ReceiptSeq = seq,
            ReceiptNo = $"{branch.Code:D3}{seq:D7}",
            Amount = request.Amount,
            ReceivedAt = receivedAt,
            CreatedAt = now,
            IdempotencyKey = key
        };

        _context.Payments.Add(payment);
        await _context.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return ToResponse(payment, branch, replayed: false, new PaymentTotals(totalPayable, paidBefore + payment.Amount, due - payment.Amount));
    }

    public async Task<ReversalResponse> ReverseAsync(Guid paymentId, ReversePaymentRequest request, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await TryReverseAsync(paymentId, request, cancellationToken);
            }
            catch (Exception ex) when (attempt < MaxAttempts && RawSql.AsPostgres(ex)?.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
            {
                _context.ChangeTracker.Clear();
            }
        }
    }

    private async Task<ReversalResponse> TryReverseAsync(Guid paymentId, ReversePaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = await _context.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken)
            ?? throw ProblemException.NotFound("PAYMENT_NOT_FOUND", $"Payment with ID '{paymentId}' was not found.");

        await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        var totalPayable = await _context.ScalarAsync<long>(
            "SELECT total_payable FROM students WHERE id = @p0 FOR UPDATE", cancellationToken, payment.StudentId);

        if (await _context.PaymentReversals.AnyAsync(r => r.PaymentId == paymentId, cancellationToken))
        {
            throw AlreadyReversed(paymentId);
        }

        var branch = await _context.Branches.AsNoTracking().FirstAsync(b => b.Id == payment.BranchId, cancellationToken);

        // A reversal is its own financial document on the same per-branch counter as payments.
        // Same transaction as the insert: a rollback also rolls the counter back, so numbers stay gapless.
        var seq = await _context.ScalarAsync<long>(
            "UPDATE branch_receipt_counters SET last_seq = last_seq + 1 WHERE branch_id = @p0 RETURNING last_seq",
            cancellationToken, branch.Id);
        if (seq == 0)
        {
            throw new InvalidOperationException($"Receipt counter row is missing for branch {branch.Id}.");
        }

        if (seq > MaxReceiptSeq)
        {
            throw ProblemException.Unprocessable("RECEIPT_SEQUENCE_EXHAUSTED", $"Branch {branch.Name} has used all {MaxReceiptSeq} receipt numbers.");
        }

        var reversal = new PaymentReversal
        {
            Id = Guid.CreateVersion7(),
            PaymentId = paymentId,
            BranchId = branch.Id,
            ReceiptSeq = seq,
            ReceiptNo = $"{branch.Code:D3}{seq:D7}",
            Reason = request.Reason!.Trim(),
            ReversedAt = DateTimeOffset.UtcNow
        };

        _context.PaymentReversals.Add(reversal);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (RawSql.AsPostgres(ex)?.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw AlreadyReversed(paymentId);
        }

        var totals = await TotalsAsync(payment.StudentId, totalPayable, cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return new ReversalResponse(
            reversal.Id, paymentId, reversal.ReceiptNo!, payment.ReceiptNo, payment.Amount, reversal.Reason, reversal.ReversedAt,
            new BranchRef(branch.Id, branch.Name, branch.Code), payment.StudentId, totals);
    }

    private static ProblemException AlreadyReversed(Guid paymentId) =>
        ProblemException.Conflict("ALREADY_REVERSED", $"Payment '{paymentId}' has already been reversed.");

    private Task<long> PaidAsync(Guid studentId, CancellationToken cancellationToken) =>
        _context.Payments.Where(p => p.StudentId == studentId && p.Reversal == null).SumAsync(p => p.Amount, cancellationToken);

    private async Task<PaymentTotals> TotalsAsync(Guid studentId, long totalPayable, CancellationToken cancellationToken)
    {
        var paid = await PaidAsync(studentId, cancellationToken);
        return new PaymentTotals(totalPayable, paid, totalPayable - paid);
    }

    private static PaymentResponse ToResponse(Payment p, Branch b, bool replayed, PaymentTotals totals) => new(
        p.Id, p.StudentId, p.ReceiptNo, p.Amount, p.ReceivedAt, p.CreatedAt, new BranchRef(b.Id, b.Name, b.Code), replayed, totals);
}
