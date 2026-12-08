using Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configurations;

public class PaymentReversalConfiguration : IEntityTypeConfiguration<PaymentReversal>
{
    public void Configure(EntityTypeBuilder<PaymentReversal> builder)
    {
        builder.ToTable("payment_reversals", t =>
        {
            t.HasCheckConstraint("ck_payment_reversals_amount_positive", "amount > 0");
            t.HasCheckConstraint("ck_payment_reversals_reason_not_blank", "length(btrim(reason)) > 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_payment_reversals");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        builder.Property(x => x.PaymentId).HasColumnName("payment_id");
        builder.Property(x => x.StudentId).HasColumnName("student_id");
        builder.Property(x => x.BranchId).HasColumnName("branch_id");
        builder.Property(x => x.Amount).HasColumnName("amount");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500).IsRequired();
        builder.Property(x => x.ReversedAt).HasColumnName("reversed_at").HasDefaultValueSql("now()");
        builder.Property(x => x.ReversedOnBdDate).HasColumnName("reversed_on_bd_date").HasColumnType("date");
        builder.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(100);
        builder.Property(x => x.ReversedBy).HasColumnName("reversed_by").HasMaxLength(100);

        builder.HasOne(x => x.Payment)
            .WithOne(x => x!.Reversal)
            .HasForeignKey<PaymentReversal>(x => x.PaymentId)
            .HasConstraintName("fk_payment_reversals_payment")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .HasConstraintName("fk_payment_reversals_student")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Branch)
            .WithMany()
            .HasForeignKey(x => x.BranchId)
            .HasConstraintName("fk_payment_reversals_branch")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PaymentId).IsUnique().HasDatabaseName("ux_payment_reversals_payment");

        builder.HasIndex(x => new { x.BranchId, x.ReversedOnBdDate })
            .HasDatabaseName("ix_payment_reversals_branch_bd_date");

        builder.HasIndex(x => x.StudentId).HasDatabaseName("ix_payment_reversals_student");

        builder.HasIndex(x => x.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName("ux_payment_reversals_idempotency_key")
            .HasFilter("idempotency_key IS NOT NULL");
    }
}
