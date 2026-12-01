namespace CampusPulse.Api.Models;

public sealed class Course
{
    private Course()
    {
    }

    public Course(string code, string title)
    {
        Id = Guid.NewGuid();
        Code = code.Trim();
        CodeKey = Code.ToUpperInvariant();
        Title = title.Trim();
    }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string CodeKey { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public ICollection<Enrollment> Enrollments { get; private set; } = new List<Enrollment>();
    public ICollection<CourseStaffAssignment> StaffAssignments { get; private set; } =
        new List<CourseStaffAssignment>();
}
