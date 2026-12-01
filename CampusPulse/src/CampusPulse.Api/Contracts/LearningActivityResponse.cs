namespace CampusPulse.Api.Contracts;

public sealed record LearningActivityResponse(
    Guid Id,
    Guid StudentId,
    Guid CourseId,
    string ExternalEventId,
    string ActivityType,
    string? ResourceTitle,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset ImportedAtUtc,
    string Source);
