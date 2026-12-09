namespace StudentFeeLedger.Api.Domain.Entities;

public class StudentCourse
{
    public Guid StudentId { get; set; }
    public Guid CourseId { get; set; }
    public long FeeAtAdmission { get; set; }
    public long DiscountShare { get; set; }
    public Course? Course { get; set; }
}
