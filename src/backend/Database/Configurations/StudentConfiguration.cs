using Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configurations;

public class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.ToTable("students", t =>
        {
            t.HasCheckConstraint("ck_students_discount_range",
                "discount_percent >= 0 AND discount_percent <= 100");
            t.HasCheckConstraint("ck_students_money_non_negative",
                "total_fee >= 0 AND discount_amount >= 0 AND total_payable >= 0 AND total_paid >= 0");
            t.HasCheckConstraint("ck_students_payable_consistent",
                "total_payable = total_fee - discount_amount");
            t.HasCheckConstraint("ck_students_not_overpaid", "total_paid <= total_payable");
            t.HasCheckConstraint("ck_students_name_not_blank", "length(btrim(name)) > 0");
            t.HasCheckConstraint("ck_students_mobile_not_blank", "length(btrim(mobile)) > 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_students");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        builder.Property(x => x.BranchId).HasColumnName("branch_id");
        builder.Property(x => x.ProgramId).HasColumnName("program_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Mobile).HasColumnName("mobile").HasMaxLength(20).IsRequired();
        builder.Property(x => x.DiscountPercent).HasColumnName("discount_percent").HasPrecision(5, 2);
        builder.Property(x => x.TotalFee).HasColumnName("total_fee");
        builder.Property(x => x.DiscountAmount).HasColumnName("discount_amount");
        builder.Property(x => x.TotalPayable).HasColumnName("total_payable");
        builder.Property(x => x.TotalPaid).HasColumnName("total_paid").HasDefaultValue(0L);
        builder.Property(x => x.EnrolledAt).HasColumnName("enrolled_at").HasDefaultValueSql("now()");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
        builder.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);

        builder.Ignore(x => x.Due);

        builder.HasOne(x => x.Branch)
            .WithMany(x => x!.Students)
            .HasForeignKey(x => x.BranchId)
            .HasConstraintName("fk_students_branch")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Program)
            .WithMany(x => x!.Students)
            .HasForeignKey(x => x.ProgramId)
            .HasConstraintName("fk_students_program")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.BranchId).HasDatabaseName("ix_students_branch");
        builder.HasIndex(x => x.ProgramId).HasDatabaseName("ix_students_program");
        builder.HasIndex(x => x.Mobile).HasDatabaseName("ix_students_mobile");

        builder.HasIndex(x => x.Name)
            .HasDatabaseName("ix_students_name_trgm")
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");

        builder.HasIndex(x => new { x.BranchId, x.ProgramId })
            .HasDatabaseName("ix_students_branch_program_due")
            .HasFilter("total_paid < total_payable");
    }
}
