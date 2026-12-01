namespace CampusPulse.Api.Services;

public interface IEngagementEvaluationService
{
    Task<EngagementEvaluationOutcome?> EvaluateCourseAsync(
        Guid courseId,
        CancellationToken cancellationToken);
}

public sealed record EngagementEvaluationOutcome(
    DateTimeOffset EvaluatedAtUtc,
    int CreatedAlertCount,
    int ReopenedAlertCount,
    int ResolvedAlertCount,
    int OpenAlertCount);
