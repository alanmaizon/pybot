using Microsoft.Extensions.Options;

namespace CampusPulse.Api.Services;

public sealed class EngagementEvaluationWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<EngagementEvaluationScheduleOptions> scheduleOptions,
    IEngagementEvaluationRunState runState,
    ILogger<EngagementEvaluationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(scheduleOptions.Value.IntervalMinutes);
        using var timer = new PeriodicTimer(interval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await EvaluateAllCoursesAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Scheduled engagement evaluation cycle failed.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    public async Task EvaluateAllCoursesAsync(CancellationToken cancellationToken)
    {
        Guid[] courseIds;
        try
        {
            using var scope = scopeFactory.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<ICampusPulseStore>();
            courseIds = (await store.GetCoursesAsync(cancellationToken))
                .Select(course => course.Id)
                .ToArray();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            runState.RecordFailed();
            throw;
        }

        var failedCourseCount = 0;
        foreach (var courseId in courseIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var scope = scopeFactory.CreateScope();
                var evaluator = scope.ServiceProvider.GetRequiredService<IEngagementEvaluationService>();
                var outcome = await evaluator.EvaluateCourseAsync(courseId, cancellationToken);
                if (outcome is null)
                {
                    logger.LogWarning(
                        "Scheduled engagement evaluation skipped course {CourseId} because it no longer exists.",
                        courseId);
                    continue;
                }

                logger.LogInformation(
                    "Scheduled engagement evaluation completed for course {CourseId}: "
                    + "{CreatedAlertCount} created, {ReopenedAlertCount} reopened, "
                    + "{ResolvedAlertCount} resolved, {OpenAlertCount} open.",
                    courseId,
                    outcome.CreatedAlertCount,
                    outcome.ReopenedAlertCount,
                    outcome.ResolvedAlertCount,
                    outcome.OpenAlertCount);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                failedCourseCount++;
                logger.LogError(exception, "Scheduled engagement evaluation failed for course {CourseId}.", courseId);
            }
        }

        runState.RecordCompleted(courseIds.Length, failedCourseCount);
    }
}
