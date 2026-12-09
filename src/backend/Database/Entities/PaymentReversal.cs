namespace Database.Entities;

public class PaymentReversal
{
    public long Id { get; set; }

    public long PaymentId { get; set; }

    public long StudentId { get; set; }

    public long BranchId { get; set; }

    public long Amount { get; set; }

    public string Reason { get; set; } = string.Empty;

    public DateTime ReversedAt { get; set; }

    public DateOnly ReversedOnBdDate { get; set; }

    public string? IdempotencyKey { get; set; }

    public string? ReversedBy { get; set; }

    public Payment? Payment { get; set; }

    public Student? Student { get; set; }

    public Branch? Branch { get; set; }
}
