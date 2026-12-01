namespace CampusPulse.Api.Contracts;

public sealed record AttendanceResponse(
    Guid Id,
    Guid StudentId,
    Guid CourseId,
    DateOnly SessionDate,
    string Status,
    DateTimeOffset RecordedAtUtc);
