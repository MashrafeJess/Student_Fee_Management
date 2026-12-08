namespace Database.Entities;

public class Course : AuditableEntity
{
    public long Id { get; set; }

    public long ProgramId { get; set; }

    public string Name { get; set; } = string.Empty;

    public long Fee { get; set; }

    public TrainingProgram? Program { get; set; }
}
