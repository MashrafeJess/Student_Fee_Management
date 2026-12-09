namespace Business.Dtos;

public class CreateBranchRequest
{
    public string Name { get; set; } = string.Empty;

    public string? CreatedBy { get; set; }
}

public class BranchDto
{
    public long Id { get; set; }

    public int Code { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }
}
