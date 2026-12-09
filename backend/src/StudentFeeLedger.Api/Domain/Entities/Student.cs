namespace StudentFeeLedger.Api.Domain.Entities;

public class Student
{
    public Guid Id { get; set; }
    public Guid BranchId { get; set; }
    public Guid ProgramId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public decimal DiscountPercent { get; set; }
    public long TotalFee { get; set; }
    public long DiscountAmount { get; set; }
    public long TotalPayable { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Branch? Branch { get; set; }
    public TrainingProgram? Program { get; set; }
    public List<StudentCourse> Courses { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
}
