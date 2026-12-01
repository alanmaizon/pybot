namespace CampusPulse.Api.Services;

public interface IEngagementEvaluationRunState
{
    EngagementEvaluationRunSnapshot GetSnapshot();
    void RecordCompleted(int courseCount, int failedCourseCount);
    void RecordFailed();
}

public sealed class EngagementEvaluationRunState(TimeProvider timeProvider) : IEngagementEvaluationRunState
{
    private readonly object _lock = new();
    private string _lastRunStatus = "NotStarted";
    private DateTimeOffset? _lastRunAtUtc;
    private DateTimeOffset? _lastSuccessfulRunAtUtc;
    private DateTimeOffset? _lastErrorAtUtc;
    private int? _lastFailedCourseCount;
    private int? _lastCourseCount;

    public EngagementEvaluationRunSnapshot GetSnapshot()
    {
        lock (_lock)
        {
            return new EngagementEvaluationRunSnapshot(
                _lastRunStatus,
                _lastRunAtUtc,
                _lastSuccessfulRunAtUtc,
                _lastErrorAtUtc,
                _lastFailedCourseCount,
                _lastCourseCount);
        }
    }

    public void RecordCompleted(int courseCount, int failedCourseCount)
    {
        var completedAtUtc = timeProvider.GetUtcNow();
        lock (_lock)
        {
            _lastRunStatus = failedCourseCount == 0 ? "Healthy" : "Degraded";
            _lastRunAtUtc = completedAtUtc;
            _lastFailedCourseCount = failedCourseCount;
            _lastCourseCount = courseCount;
            if (failedCourseCount == 0)
            {
                _lastSuccessfulRunAtUtc = completedAtUtc;
            }
            else
            {
                _lastErrorAtUtc = completedAtUtc;
            }
        }
    }

    public void RecordFailed()
    {
        var failedAtUtc = timeProvider.GetUtcNow();
        lock (_lock)
        {
            _lastRunStatus = "Failed";
            _lastRunAtUtc = failedAtUtc;
            _lastErrorAtUtc = failedAtUtc;
            _lastFailedCourseCount = null;
            _lastCourseCount = null;
        }
    }
}

public sealed record EngagementEvaluationRunSnapshot(
    string LastRunStatus,
    DateTimeOffset? LastRunAtUtc,
    DateTimeOffset? LastSuccessfulRunAtUtc,
    DateTimeOffset? LastErrorAtUtc,
    int? LastFailedCourseCount,
    int? LastCourseCount);
