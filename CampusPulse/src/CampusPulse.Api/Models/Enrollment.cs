namespace CampusPulse.Api.Models;

public sealed class Enrollment
{
    private Enrollment()
    {
    }

    public Enrollment(Guid studentId, Guid courseId, DateTimeOffset enrolledAtUtc)
    {
        StudentId = studentId;
        CourseId = courseId;
        EnrolledAtUtc = enrolledAtUtc.ToUniversalTime();
    }

    public Guid StudentId { get; private set; }
    public Guid CourseId { get; private set; }
    public DateTimeOffset EnrolledAtUtc { get; private set; }
    public Student Student { get; private set; } = null!;
    public Course Course { get; private set; } = null!;
}
