namespace Business.Dtos;

public class DailyCollectionDto
{
    public long BranchId { get; set; }

    public string BranchName { get; set; } = string.Empty;

    public DateOnly Date { get; set; }

    public int PaymentCount { get; set; }

    public long PaymentTotal { get; set; }

    public int ReversalCount { get; set; }

    public long ReversalTotal { get; set; }

    public long NetTotal { get; set; }

    public List<PaymentDto> Payments { get; set; } = new();

    public List<ReversalDto> Reversals { get; set; } = new();
}
