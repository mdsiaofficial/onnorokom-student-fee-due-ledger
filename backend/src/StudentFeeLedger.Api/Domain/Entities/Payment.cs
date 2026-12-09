namespace StudentFeeLedger.Api.Domain.Entities;

public class Payment
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public Guid BranchId { get; set; }
    public string ReceiptNo { get; set; } = string.Empty;
    public long ReceiptSeq { get; set; }
    public long Amount { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public Student? Student { get; set; }
    public Branch? Branch { get; set; }
    public PaymentReversal? Reversal { get; set; }
}
