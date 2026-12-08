using Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configurations;

public class BranchReceiptSequenceConfiguration : IEntityTypeConfiguration<BranchReceiptSequence>
{
    public void Configure(EntityTypeBuilder<BranchReceiptSequence> builder)
    {
        builder.ToTable("branch_receipt_sequences", t =>
            t.HasCheckConstraint("ck_branch_receipt_sequences_range", "next_value BETWEEN 1 AND 10000000"));

        builder.HasKey(x => x.BranchId).HasName("pk_branch_receipt_sequences");

        builder.Property(x => x.BranchId).HasColumnName("branch_id").ValueGeneratedNever();
        builder.Property(x => x.NextValue).HasColumnName("next_value").HasDefaultValue(1L);
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasOne(x => x.Branch)
            .WithOne(x => x!.ReceiptSequence)
            .HasForeignKey<BranchReceiptSequence>(x => x.BranchId)
            .HasConstraintName("fk_branch_receipt_sequences_branch")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
