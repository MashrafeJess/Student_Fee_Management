namespace Database.Entities;

public class Student : AuditableEntity
{
    public long Id { get; set; }

    public long BranchId { get; set; }

    public long ProgramId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Mobile { get; set; } = string.Empty;

    public decimal DiscountPercent { get; set; }

    public long TotalFee { get; set; }

    public long DiscountAmount { get; set; }

    public long TotalPayable { get; set; }

    public long TotalPaid { get; set; }

    public DateTime EnrolledAt { get; set; }

    public long Due => TotalPayable - TotalPaid;

    public Branch? Branch { get; set; }

    public TrainingProgram? Program { get; set; }

    public ICollection<StudentCourse> Courses { get; set; } = new List<StudentCourse>();

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
