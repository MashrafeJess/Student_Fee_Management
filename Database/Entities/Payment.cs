namespace Database.Entities;

public class Payment
{
    public long Id { get; set; }

    public long StudentId { get; set; }

    public long BranchId { get; set; }

    public long Amount { get; set; }

    public string ReceiptNo { get; set; } = string.Empty;

    public DateTime ReceivedAt { get; set; }

    public DateOnly ReceivedOnBdDate { get; set; }

    public bool IsReversed { get; set; }

    public string? IdempotencyKey { get; set; }

    public string? CashierName { get; set; }

    public DateTime CreatedAt { get; set; }

    public Student? Student { get; set; }

    public Branch? Branch { get; set; }

    public PaymentReversal? Reversal { get; set; }
}
