using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Api.Domain.Entities;

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", t =>
        {
            t.HasCheckConstraint("ck_payments_amount_positive", "amount > 0");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.ReceiptNo).HasColumnType("character(10)").IsFixedLength().HasMaxLength(10).IsRequired();
        builder.Property(p => p.ReceiptSeq).IsRequired();
        builder.Property(p => p.Amount).IsRequired();
        builder.Property(p => p.ReceivedAt).IsRequired();
        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.IdempotencyKey).HasMaxLength(100).IsRequired();

        builder.HasOne(p => p.Branch).WithMany().HasForeignKey(p => p.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Reversal).WithOne(r => r.Payment).HasForeignKey<PaymentReversal>(r => r.PaymentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.ReceiptNo).IsUnique();
        builder.HasIndex(p => p.IdempotencyKey).IsUnique();
        builder.HasIndex(p => new { p.BranchId, p.ReceiptSeq }).IsUnique();
        builder.HasIndex(p => new { p.BranchId, p.ReceivedAt });
        builder.HasIndex(p => p.StudentId);
    }
}

public class PaymentReversalConfiguration : IEntityTypeConfiguration<PaymentReversal>
{
    public void Configure(EntityTypeBuilder<PaymentReversal> builder)
    {
        builder.ToTable("payment_reversals");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.ReceiptNo).HasColumnType("character(10)").IsFixedLength().HasMaxLength(10);
        builder.Property(r => r.ReceiptSeq);
        builder.Property(r => r.Reason).HasMaxLength(500).IsRequired();
        builder.Property(r => r.ReversedAt).IsRequired();
        builder.HasOne(r => r.Branch).WithMany().HasForeignKey(r => r.BranchId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.PaymentId).IsUnique();
        builder.HasIndex(r => r.ReceiptNo).IsUnique();
        builder.HasIndex(r => new { r.BranchId, r.ReceiptSeq }).IsUnique();
        builder.HasIndex(r => new { r.BranchId, r.ReversedAt });
    }
}
