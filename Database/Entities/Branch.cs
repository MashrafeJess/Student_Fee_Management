namespace Database.Entities;

public class Branch : AuditableEntity
{
    public long Id { get; set; }

    public int Code { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public BranchReceiptSequence? ReceiptSequence { get; set; }

    public ICollection<Student> Students { get; set; } = new List<Student>();

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
