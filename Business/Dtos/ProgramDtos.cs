namespace Business.Dtos;

public class CreateProgramRequest
{
    public string Name { get; set; } = string.Empty;

    public List<CreateCourseRequest> Courses { get; set; } = new();

    public string? CreatedBy { get; set; }
}

public class CreateCourseRequest
{
    public string Name { get; set; } = string.Empty;

    public long Fee { get; set; }
}

public class UpdateCourseFeeRequest
{
    public long Fee { get; set; }

    public string? UpdatedBy { get; set; }
}

public class ProgramDto
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public List<CourseDto> Courses { get; set; } = new();
}

public class CourseDto
{
    public long Id { get; set; }

    public long ProgramId { get; set; }

    public string Name { get; set; } = string.Empty;

    public long Fee { get; set; }
}
