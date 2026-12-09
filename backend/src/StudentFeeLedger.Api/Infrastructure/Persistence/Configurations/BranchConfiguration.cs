using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Api.Domain.Entities;

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Configurations;

public class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("branches", t =>
        {
            t.HasCheckConstraint("ck_branches_code_range", "code BETWEEN 1 AND 999");
        });

        builder.HasKey(b => b.Id);
        builder.Property(b => b.Name).HasMaxLength(120).IsRequired();
        builder.Property(b => b.Code).IsRequired();
        builder.Property(b => b.CreatedAt).IsRequired();

        builder.HasIndex(b => b.Name).IsUnique();
        builder.HasIndex(b => b.Code).IsUnique();
    }
}

public class BranchReceiptCounterConfiguration : IEntityTypeConfiguration<BranchReceiptCounter>
{
    public void Configure(EntityTypeBuilder<BranchReceiptCounter> builder)
    {
        builder.ToTable("branch_receipt_counters");
        builder.HasKey(c => c.BranchId);
        builder.Property(c => c.LastSeq).IsRequired();
        builder.HasOne<Branch>()
            .WithOne()
            .HasForeignKey<BranchReceiptCounter>(c => c.BranchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
