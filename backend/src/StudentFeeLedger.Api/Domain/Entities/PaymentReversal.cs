namespace StudentFeeLedger.Api.Domain.Entities;

public class PaymentReversal
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public Guid BranchId { get; set; }
    public string? ReceiptNo { get; set; }
    public long? ReceiptSeq { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset ReversedAt { get; set; }
    public Payment? Payment { get; set; }
    public Branch? Branch { get; set; }
}
