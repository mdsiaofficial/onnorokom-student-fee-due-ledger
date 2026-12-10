namespace StudentFeeLedger.Api.Contracts.Responses;

public record BranchResponse(Guid Id, string Name, short Code, DateTimeOffset CreatedAt);

public record BranchRef(Guid Id, string Name, short Code);

public record ProgramRef(Guid Id, string Name);

public record CourseResponse(Guid Id, Guid ProgramId, string Name, long CurrentFee);

public record ProgramResponse(Guid Id, string Name, DateTimeOffset CreatedAt, IReadOnlyList<CourseResponse> Courses);

public record StudentCourseResponse(Guid CourseId, string Name, long Fee, long DiscountShare, long Payable);

public record StudentTotals(
    long TotalFee, decimal DiscountPercent, long DiscountAmount, long TotalPayable, long TotalPaid, long Due);

public record ReversalInfo(Guid Id, string? ReceiptNo, string Reason, DateTimeOffset ReversedAt, BranchRef Branch);

public record PaymentItem(
    Guid Id,
    string ReceiptNo,
    long Amount,
    BranchRef Branch,
    DateTimeOffset ReceivedAt,
    DateTimeOffset CreatedAt,
    ReversalInfo? Reversal);

public record StudentDetailResponse(
    Guid Id,
    string Name,
    string Mobile,
    DateTimeOffset CreatedAt,
    BranchRef Branch,
    ProgramRef Program,
    IReadOnlyList<StudentCourseResponse> Courses,
    StudentTotals Totals,
    IReadOnlyList<PaymentItem> Payments);

public record StudentListItem(
    Guid Id,
    string Name,
    string Mobile,
    BranchRef Branch,
    ProgramRef Program,
    long TotalPayable,
    long TotalPaid,
    long Due,
    DateTimeOffset CreatedAt);

public record PaymentTotals(long TotalPayable, long TotalPaid, long Due);

public record PaymentResponse(
    Guid Id,
    Guid StudentId,
    string ReceiptNo,
    long Amount,
    DateTimeOffset ReceivedAt,
    DateTimeOffset CreatedAt,
    BranchRef Branch,
    bool Replayed,
    PaymentTotals Totals);

public record ReversalResponse(
    Guid Id,
    Guid PaymentId,
    string ReceiptNo,
    string PaymentReceiptNo,
    long Amount,
    string Reason,
    DateTimeOffset ReversedAt,
    BranchRef Branch,
    Guid StudentId,
    PaymentTotals Totals);

public record CollectionPaymentRow(
    Guid Id, string ReceiptNo, Guid StudentId, string StudentName, long Amount, DateTimeOffset ReceivedAt);

public record CollectionReversalRow(
    Guid Id,
    Guid PaymentId,
    string? ReceiptNo,
    string PaymentReceiptNo,
    Guid StudentId,
    string StudentName,
    long Amount,
    string Reason,
    DateTimeOffset ReversedAt,
    DateTimeOffset PaymentReceivedAt);

public record CollectionTotals(
    int PaymentsCount, long PaymentsTotal, int ReversalsCount, long ReversalsTotal, long NetTotal);

public record CollectionReportResponse(
    string Date,
    BranchRef Branch,
    IReadOnlyList<CollectionPaymentRow> Payments,
    IReadOnlyList<CollectionReversalRow> Reversals,
    CollectionTotals Totals);

public record DueReportProgramRow(
    Guid ProgramId, string ProgramName, int StudentCount, long TotalPayable, long TotalPaid, long TotalDue);

public record DueReportTotals(int StudentCount, long TotalPayable, long TotalPaid, long TotalDue);

public record DueReportResponse(BranchRef Branch, IReadOnlyList<DueReportProgramRow> Programs, DueReportTotals Totals);
