using Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", t =>
        {
            t.HasCheckConstraint("ck_payments_amount_positive", "amount > 0");
            t.HasCheckConstraint("ck_payments_receipt_format", "receipt_no ~ '^[0-9]{10}$'");
        });

        builder.HasKey(x => x.Id).HasName("pk_payments");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        builder.Property(x => x.StudentId).HasColumnName("student_id");
        builder.Property(x => x.BranchId).HasColumnName("branch_id");
        builder.Property(x => x.Amount).HasColumnName("amount");
        builder.Property(x => x.ReceiptNo).HasColumnName("receipt_no").HasColumnType("char(10)").IsRequired();
        builder.Property(x => x.ReceivedAt).HasColumnName("received_at");
        builder.Property(x => x.ReceivedOnBdDate).HasColumnName("received_on_bd_date").HasColumnType("date");
        builder.Property(x => x.IsReversed).HasColumnName("is_reversed").HasDefaultValue(false);
        builder.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(100);
        builder.Property(x => x.CashierName).HasColumnName("cashier_name").HasMaxLength(100);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");

        builder.HasOne(x => x.Student)
            .WithMany(x => x!.Payments)
            .HasForeignKey(x => x.StudentId)
            .HasConstraintName("fk_payments_student")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Branch)
            .WithMany(x => x!.Payments)
            .HasForeignKey(x => x.BranchId)
            .HasConstraintName("fk_payments_branch")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ReceiptNo).IsUnique().HasDatabaseName("ux_payments_receipt_no");

        builder.HasIndex(x => new { x.BranchId, x.ReceivedOnBdDate })
            .HasDatabaseName("ix_payments_branch_bd_date");

        builder.HasIndex(x => new { x.StudentId, x.ReceivedAt })
            .HasDatabaseName("ix_payments_student_received_at")
            .IsDescending(false, true);

        builder.HasIndex(x => x.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName("ux_payments_idempotency_key")
            .HasFilter("idempotency_key IS NOT NULL");
    }
}
