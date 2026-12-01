namespace CampusPulse.Api.Models;

public sealed class CourseStaffAssignment
{
    private CourseStaffAssignment()
    {
    }

    public CourseStaffAssignment(Guid courseId, string staffSubject, DateTimeOffset assignedAtUtc)
    {
        CourseId = courseId;
        StaffSubject = staffSubject;
        AssignedAtUtc = assignedAtUtc.ToUniversalTime();
    }

    public Guid CourseId { get; private set; }
    public string StaffSubject { get; private set; } = string.Empty;
    public DateTimeOffset AssignedAtUtc { get; private set; }
    public Course Course { get; private set; } = null!;
}
