namespace Business.Dtos;

public class TakePaymentRequest
{
    public long BranchId { get; set; }

    public long Amount { get; set; }

    public DateTime? ReceivedAt { get; set; }

    public string? CashierName { get; set; }

    public string? IdempotencyKey { get; set; }
}

public class ReversePaymentRequest
{
    public string Reason { get; set; } = string.Empty;

    public string? ReversedBy { get; set; }

    public string? IdempotencyKey { get; set; }
}

public class PaymentDto
{
    public long Id { get; set; }

    public long StudentId { get; set; }

    public string StudentName { get; set; } = string.Empty;

    public long BranchId { get; set; }

    public string BranchName { get; set; } = string.Empty;

    public long Amount { get; set; }

    public string ReceiptNo { get; set; } = string.Empty;

    public DateTime ReceivedAt { get; set; }

    public bool IsReversed { get; set; }

    public string? CashierName { get; set; }
}

public class ReversalDto
{
    public long Id { get; set; }

    public long PaymentId { get; set; }

    public string ReceiptNo { get; set; } = string.Empty;

    public long BranchId { get; set; }

    public string BranchName { get; set; } = string.Empty;

    public long Amount { get; set; }

    public string Reason { get; set; } = string.Empty;

    public DateTime ReversedAt { get; set; }

    public string? ReversedBy { get; set; }
}
