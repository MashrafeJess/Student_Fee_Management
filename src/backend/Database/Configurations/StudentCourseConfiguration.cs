using Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configurations;

public class StudentCourseConfiguration : IEntityTypeConfiguration<StudentCourse>
{
    public void Configure(EntityTypeBuilder<StudentCourse> builder)
    {
        builder.ToTable("student_courses", t =>
            t.HasCheckConstraint("ck_student_courses_fee_non_negative", "fee >= 0"));

        builder.HasKey(x => x.Id).HasName("pk_student_courses");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        builder.Property(x => x.StudentId).HasColumnName("student_id");
        builder.Property(x => x.CourseId).HasColumnName("course_id");
        builder.Property(x => x.CourseName).HasColumnName("course_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Fee).HasColumnName("fee");

        builder.HasOne(x => x.Student)
            .WithMany(x => x!.Courses)
            .HasForeignKey(x => x.StudentId)
            .HasConstraintName("fk_student_courses_student")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Course)
            .WithMany()
            .HasForeignKey(x => x.CourseId)
            .HasConstraintName("fk_student_courses_course")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.StudentId, x.CourseId })
            .IsUnique()
            .HasDatabaseName("ux_student_courses_student_course");
    }
}
