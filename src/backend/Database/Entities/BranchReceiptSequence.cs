namespace Database.Entities;

public class BranchReceiptSequence
{
    public long BranchId { get; set; }

    public long NextValue { get; set; } = 1;

    public DateTime UpdatedAt { get; set; }

    public Branch? Branch { get; set; }
}
