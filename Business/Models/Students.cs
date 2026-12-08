namespace Business.Models
{
    public class Students : BaseModel
    {
        public string StudentId { get; set; } = Guid.NewGuid().ToString();
        public long BranchId { get; set; }
        public long ProgramId { get; set; }
        public List<long> CourseIds { get; set; } = [];
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public long StudentRollNumber { get; set; }
    }
}
