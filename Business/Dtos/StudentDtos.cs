namespace Business.Dtos;

public class EnrollStudentRequest
{
    public long BranchId { get; set; }

    public long ProgramId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Mobile { get; set; } = string.Empty;

    public List<long> CourseIds { get; set; } = new();

    public decimal DiscountPercent { get; set; }

    public string? CreatedBy { get; set; }
}

public class StudentListItemDto
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Mobile { get; set; } = string.Empty;

    public long BranchId { get; set; }

    public string BranchName { get; set; } = string.Empty;

    public long ProgramId { get; set; }

    public string ProgramName { get; set; } = string.Empty;

    public long TotalPayable { get; set; }

    public long TotalPaid { get; set; }

    public long Due { get; set; }
}

public class StudentCourseDto
{
    public long CourseId { get; set; }

    public string CourseName { get; set; } = string.Empty;

    public long Fee { get; set; }
}

public class StudentDetailsDto
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Mobile { get; set; } = string.Empty;

    public long BranchId { get; set; }

    public string BranchName { get; set; } = string.Empty;

    public long ProgramId { get; set; }

    public string ProgramName { get; set; } = string.Empty;

    public decimal DiscountPercent { get; set; }

    public long TotalFee { get; set; }

    public long DiscountAmount { get; set; }

    public long TotalPayable { get; set; }

    public long TotalPaid { get; set; }

    public long Due { get; set; }

    public DateTime EnrolledAt { get; set; }

    public List<StudentCourseDto> Courses { get; set; } = new();

    public List<PaymentDto> Payments { get; set; } = new();

    public List<ReversalDto> Reversals { get; set; } = new();
}
