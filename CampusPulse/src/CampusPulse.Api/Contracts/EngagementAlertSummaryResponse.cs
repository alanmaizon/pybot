namespace CampusPulse.Api.Contracts;

/// <summary>Aggregate alert counts for a course, without student-level details.</summary>
public sealed record EngagementAlertSummaryResponse(
    IReadOnlyCollection<EngagementAlertCountResponse> Counts);

/// <summary>The count of alerts for one rule and status.</summary>
public sealed record EngagementAlertCountResponse(
    string RuleCode,
    string Status,
    int Count);
