namespace Database.Entities;

public class TrainingProgram : AuditableEntity
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public ICollection<Course> Courses { get; set; } = new List<Course>();

    public ICollection<Student> Students { get; set; } = new List<Student>();
}
