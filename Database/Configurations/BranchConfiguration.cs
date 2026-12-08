using Database.Context;
using Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configurations;

public class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("branches", t =>
        {
            t.HasCheckConstraint("ck_branches_code_range", "code BETWEEN 1 AND 999");
            t.HasCheckConstraint("ck_branches_name_not_blank", "length(btrim(name)) > 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_branches");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        builder.Property(x => x.Code)
            .HasColumnName("code")
            .HasDefaultValueSql($"nextval('{FeeLedgerDbContext.BranchCodeSequence}')");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
        builder.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("ux_branches_code");
        builder.HasIndex(x => x.Name).IsUnique().HasDatabaseName("ux_branches_name");
    }
}
