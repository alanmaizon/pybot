namespace CampusPulse.Api.Contracts;

public sealed record EngagementAlertResponse(
    Guid Id,
    Guid StudentId,
    Guid CourseId,
    string RuleCode,
    string Title,
    string Description,
    string Status,
    DateTimeOffset TriggeredAtUtc,
    DateTimeOffset LastEvaluatedAtUtc,
    Guid? SupportCaseId);
