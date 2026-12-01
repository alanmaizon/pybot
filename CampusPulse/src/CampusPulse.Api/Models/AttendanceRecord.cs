namespace CampusPulse.Api.Models;

public sealed class AttendanceRecord
{
    private AttendanceRecord()
    {
    }

    public AttendanceRecord(Guid studentId, Guid courseId, DateOnly sessionDate, AttendanceStatus status)
    {
        Id = Guid.NewGuid();
        StudentId = studentId;
        CourseId = courseId;
        SessionDate = sessionDate;
        Status = status;
        RecordedAtUtc = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid StudentId { get; private set; }
    public Guid CourseId { get; private set; }
    public DateOnly SessionDate { get; private set; }
    public AttendanceStatus Status { get; private set; }
    public DateTimeOffset RecordedAtUtc { get; private set; }
    public Enrollment Enrollment { get; private set; } = null!;
}
