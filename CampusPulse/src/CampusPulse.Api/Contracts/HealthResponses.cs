namespace CampusPulse.Api.Contracts;

/// <summary>Reports whether the API process is responsive.</summary>
public sealed record LivenessResponse(string Status);

/// <summary>Reports readiness and the status of required dependencies.</summary>
public sealed record ReadinessResponse(string Status, IReadOnlyDictionary<string, string> Checks);

/// <summary>Reports the latest scheduled engagement evaluation outcome.</summary>
public sealed record EngagementEvaluationStatusResponse(
    string LastRunStatus,
    DateTimeOffset? LastRunAtUtc,
    DateTimeOffset? LastSuccessfulRunAtUtc,
    DateTimeOffset? LastErrorAtUtc,
    int? LastFailedCourseCount,
    int? LastCourseCount);
