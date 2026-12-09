using Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configurations;

public class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courses", t =>
        {
            t.HasCheckConstraint("ck_courses_fee_non_negative", "fee >= 0");
            t.HasCheckConstraint("ck_courses_name_not_blank", "length(btrim(name)) > 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_courses");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        builder.Property(x => x.ProgramId).HasColumnName("program_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Fee).HasColumnName("fee");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
        builder.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);

        builder.HasOne(x => x.Program)
            .WithMany(x => x!.Courses)
            .HasForeignKey(x => x.ProgramId)
            .HasConstraintName("fk_courses_program")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ProgramId, x.Name })
            .IsUnique()
            .HasDatabaseName("ux_courses_program_name");
    }
}
