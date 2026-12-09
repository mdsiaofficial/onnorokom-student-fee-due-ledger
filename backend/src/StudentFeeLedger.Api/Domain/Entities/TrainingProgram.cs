namespace StudentFeeLedger.Api.Domain.Entities;

public class TrainingProgram
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public List<Course> Courses { get; set; } = [];
}
