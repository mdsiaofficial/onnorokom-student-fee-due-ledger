namespace StudentFeeLedger.Api.Domain.Entities;

public class BranchReceiptCounter
{
    public Guid BranchId { get; set; }
    public long LastSeq { get; set; }
}
