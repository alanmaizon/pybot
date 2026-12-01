namespace CampusPulse.Api.Models;

public sealed class EngagementAlert
{
    private EngagementAlert()
    {
    }

    public EngagementAlert(
        Guid studentId,
        Guid courseId,
        string ruleCode,
        string title,
        string description,
        DateTimeOffset evaluatedAtUtc)
    {
        Id = Guid.NewGuid();
        StudentId = studentId;
        CourseId = courseId;
        RuleCode = ruleCode;
        Title = title;
        Description = description;
        Status = EngagementAlertStatus.Open;
        TriggeredAtUtc = evaluatedAtUtc;
        LastEvaluatedAtUtc = evaluatedAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid StudentId { get; private set; }
    public Guid CourseId { get; private set; }
    public string RuleCode { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public EngagementAlertStatus Status { get; private set; }
    public DateTimeOffset TriggeredAtUtc { get; private set; }
    public DateTimeOffset LastEvaluatedAtUtc { get; private set; }
    public Enrollment Enrollment { get; private set; } = null!;
    public SupportCase? SupportCase { get; private set; }

    public void Refresh(string title, string description, DateTimeOffset evaluatedAtUtc)
    {
        Title = title;
        Description = description;
        LastEvaluatedAtUtc = evaluatedAtUtc;
    }

    public void Reopen(string title, string description, DateTimeOffset evaluatedAtUtc)
    {
        Refresh(title, description, evaluatedAtUtc);
        Status = EngagementAlertStatus.Open;
        TriggeredAtUtc = evaluatedAtUtc;
    }

    public void Resolve(DateTimeOffset evaluatedAtUtc)
    {
        Status = EngagementAlertStatus.Resolved;
        LastEvaluatedAtUtc = evaluatedAtUtc;
    }
}
