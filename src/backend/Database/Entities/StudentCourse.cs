namespace Database.Entities;

public class StudentCourse
{
    public long Id { get; set; }

    public long StudentId { get; set; }

    public long CourseId { get; set; }

    public string CourseName { get; set; } = string.Empty;

    public long Fee { get; set; }

    public Student? Student { get; set; }

    public Course? Course { get; set; }
}
