namespace CampusPulse.Api.Contracts;

public sealed record SupportCaseResponse(
    Guid Id,
    Guid AlertId,
    Guid StudentId,
    Guid CourseId,
    string Summary,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    IReadOnlyCollection<SupportActionResponse> Actions);

public sealed record SupportActionResponse(
    Guid Id,
    string Note,
    DateTimeOffset RecordedAtUtc,
    string RecordedBySubject);
