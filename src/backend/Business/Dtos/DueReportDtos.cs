namespace Business.Dtos;

public class BranchDueReportDto
{
    public long BranchId { get; set; }

    public string BranchName { get; set; } = string.Empty;

    public int StudentCount { get; set; }

    public long TotalPayable { get; set; }

    public long TotalPaid { get; set; }

    public long TotalDue { get; set; }

    public List<ProgramDueDto> Programs { get; set; } = new();
}

public class ProgramDueDto
{
    public long ProgramId { get; set; }

    public string ProgramName { get; set; } = string.Empty;

    public int StudentCount { get; set; }

    public long TotalPayable { get; set; }

    public long TotalPaid { get; set; }

    public long TotalDue { get; set; }
}
