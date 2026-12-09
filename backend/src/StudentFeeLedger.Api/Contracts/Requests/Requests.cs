namespace StudentFeeLedger.Api.Contracts.Requests;

public record CreateBranchRequest(string? Name);

public record CreateCourseRequest(string? Name, long Fee);

public record CreateProgramRequest(string? Name, List<CreateCourseRequest>? Courses);

public record UpdateCourseRequest(long Fee);

public record CreateStudentRequest(
    string? Name,
    string? Mobile,
    Guid BranchId,
    Guid ProgramId,
    List<Guid>? CourseIds,
    decimal DiscountPercent);

public record CreatePaymentRequest(Guid BranchId, long Amount, DateTimeOffset? ReceivedAt);

public record ReversePaymentRequest(string? Reason);
