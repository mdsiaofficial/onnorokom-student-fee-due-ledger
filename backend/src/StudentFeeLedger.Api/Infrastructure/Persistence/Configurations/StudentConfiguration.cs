using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Api.Domain.Entities;

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Configurations;

public class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.ToTable("students", t =>
        {
            t.HasCheckConstraint("ck_students_discount_percent_range", "discount_percent BETWEEN 0 AND 100");
            t.HasCheckConstraint("ck_students_amounts_consistent",
                "total_fee >= 0 AND discount_amount >= 0 AND total_payable = total_fee - discount_amount AND total_payable >= 0");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(120).IsRequired();
        builder.Property(s => s.Mobile).HasMaxLength(20).IsRequired();
        builder.Property(s => s.DiscountPercent).HasColumnType("numeric(5,2)").IsRequired();
        builder.Property(s => s.TotalFee).IsRequired();
        builder.Property(s => s.DiscountAmount).IsRequired();
        builder.Property(s => s.TotalPayable).IsRequired();
        builder.Property(s => s.CreatedAt).IsRequired();

        builder.HasOne(s => s.Branch).WithMany().HasForeignKey(s => s.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Program).WithMany().HasForeignKey(s => s.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Courses).WithOne().HasForeignKey(c => c.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Payments).WithOne(p => p.Student).HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.Name);
        builder.HasIndex(s => s.Mobile);
        builder.HasIndex(s => s.BranchId);
        builder.HasIndex(s => s.CreatedAt);
    }
}

public class StudentCourseConfiguration : IEntityTypeConfiguration<StudentCourse>
{
    public void Configure(EntityTypeBuilder<StudentCourse> builder)
    {
        builder.ToTable("student_courses", t =>
        {
            t.HasCheckConstraint("ck_student_courses_amounts", "fee_at_admission >= 0 AND discount_share >= 0 AND discount_share <= fee_at_admission");
        });

        builder.HasKey(c => new { c.StudentId, c.CourseId });
        builder.Property(c => c.FeeAtAdmission).IsRequired();
        builder.Property(c => c.DiscountShare).IsRequired();
        builder.HasOne(c => c.Course).WithMany().HasForeignKey(c => c.CourseId).OnDelete(DeleteBehavior.Restrict);
    }
}
