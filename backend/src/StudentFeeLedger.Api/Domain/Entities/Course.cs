namespace StudentFeeLedger.Api.Domain.Entities;

public class Course
{
    public Guid Id { get; set; }
    public Guid ProgramId { get; set; }
    public string Name { get; set; } = string.Empty;
    public long CurrentFee { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public TrainingProgram? Program { get; set; }
}
