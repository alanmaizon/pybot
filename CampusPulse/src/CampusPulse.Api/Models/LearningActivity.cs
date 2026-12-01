namespace CampusPulse.Api.Models;

public sealed class LearningActivity
{
    public const string SimulatedCanvasSource = "canvas-simulation";

    private LearningActivity()
    {
    }

    public LearningActivity(
        Guid studentId,
        Guid courseId,
        string externalEventId,
        string activityType,
        string? resourceTitle,
        DateTimeOffset occurredAtUtc)
    {
        Id = Guid.NewGuid();
        StudentId = studentId;
        CourseId = courseId;
        ExternalEventId = externalEventId.Trim();
        ActivityType = activityType.Trim();
        ResourceTitle = string.IsNullOrWhiteSpace(resourceTitle) ? null : resourceTitle.Trim();
        OccurredAtUtc = occurredAtUtc.UtcDateTime;
        ImportedAtUtc = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid StudentId { get; private set; }
    public Guid CourseId { get; private set; }
    public string ExternalEventId { get; private set; } = string.Empty;
    public string ActivityType { get; private set; } = string.Empty;
    public string? ResourceTitle { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }
    public DateTimeOffset ImportedAtUtc { get; private set; }
    public string Source { get; private set; } = SimulatedCanvasSource;
    public Enrollment Enrollment { get; private set; } = null!;
}
