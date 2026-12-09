namespace StudentFeeLedger.Api.Domain.Entities;

public class Branch
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public short Code { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
