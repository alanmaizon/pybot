namespace CampusPulse.Api.Contracts;

public sealed record EngagementEvaluationResponse(
    DateTimeOffset EvaluatedAtUtc,
    int CreatedAlertCount,
    int ReopenedAlertCount,
    int ResolvedAlertCount,
    int OpenAlertCount);
