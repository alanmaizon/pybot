using CampusPulse.Api.Data;
using CampusPulse.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CampusPulse.Api.Services;

public sealed class EngagementEvaluationService(
    CampusPulseDbContext dbContext,
    IOptions<EngagementRuleOptions> ruleOptions,
    TimeProvider timeProvider) : IEngagementEvaluationService
{
    private const string LowAttendanceRule = "low-attendance";
    private const string LearningInactivityRule = "learning-inactivity";

    public async Task<EngagementEvaluationOutcome?> EvaluateCourseAsync(
        Guid courseId,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Courses.AnyAsync(course => course.Id == courseId, cancellationToken))
        {
            return null;
        }

        var options = ruleOptions.Value;
        var evaluatedAtUtc = timeProvider.GetUtcNow();
        var evaluatedDate = DateOnly.FromDateTime(evaluatedAtUtc.UtcDateTime);
        var firstAttendanceDate = evaluatedDate.AddDays(-(options.AttendanceLookbackDays - 1));
        var activityCutoffUtc = evaluatedAtUtc.AddDays(-options.LearningInactivityDays);

        var enrollments = await dbContext.Enrollments
            .AsNoTracking()
            .Where(enrollment => enrollment.CourseId == courseId)
            .ToArrayAsync(cancellationToken);
        var studentIds = enrollments.Select(enrollment => enrollment.StudentId).ToArray();
        var attendance = await dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(record =>
                record.CourseId == courseId
                && studentIds.Contains(record.StudentId)
                && record.SessionDate >= firstAttendanceDate
                && record.SessionDate <= evaluatedDate)
            .ToArrayAsync(cancellationToken);
        var activities = await dbContext.LearningActivities
            .AsNoTracking()
            .Where(activity =>
                activity.CourseId == courseId
                && studentIds.Contains(activity.StudentId)
                && activity.OccurredAtUtc >= activityCutoffUtc.UtcDateTime
                && activity.OccurredAtUtc <= evaluatedAtUtc.UtcDateTime)
            .Select(activity => activity.StudentId)
            .Distinct()
            .ToArrayAsync(cancellationToken);
        var studentsWithRecentActivity = activities.ToHashSet();
        var existingAlerts = await dbContext.EngagementAlerts
            .Where(alert => alert.CourseId == courseId)
            .ToArrayAsync(cancellationToken);
        var desiredAlerts = new Dictionary<(Guid StudentId, string RuleCode), (string Title, string Description)>();

        foreach (var enrollment in enrollments)
        {
            var studentAttendance = attendance
                .Where(record => record.StudentId == enrollment.StudentId && record.Status != AttendanceStatus.Excused)
                .ToArray();
            if (studentAttendance.Length >= options.MinimumAttendanceSessions)
            {
                var attendedCount = studentAttendance.Count(record =>
                    record.Status is AttendanceStatus.Present or AttendanceStatus.Late);
                var attendanceRate = (double)attendedCount / studentAttendance.Length;
                if (attendanceRate < options.MinimumAttendanceRate)
                {
                    var percentage = attendanceRate * 100;
                    desiredAlerts[(enrollment.StudentId, LowAttendanceRule)] = (
                        "Low attendance",
                        $"Attended {attendedCount} of {studentAttendance.Length} non-excused sessions "
                        + $"in the last {options.AttendanceLookbackDays} days ({percentage:F0}%), "
                        + $"below the configured {options.MinimumAttendanceRate:P0} threshold.");
                }
            }

            if (enrollment.EnrolledAtUtc <= activityCutoffUtc
                && !studentsWithRecentActivity.Contains(enrollment.StudentId))
            {
                desiredAlerts[(enrollment.StudentId, LearningInactivityRule)] = (
                    "No recent learning activity",
                    $"No learning activity was recorded in the last {options.LearningInactivityDays} days.");
            }
        }

        var createdAlertCount = 0;
        var reopenedAlertCount = 0;
        var resolvedAlertCount = 0;
        foreach (var alert in existingAlerts)
        {
            var key = (alert.StudentId, alert.RuleCode);
            if (desiredAlerts.Remove(key, out var details))
            {
                if (alert.Status == EngagementAlertStatus.Resolved)
                {
                    alert.Reopen(details.Title, details.Description, evaluatedAtUtc);
                    reopenedAlertCount++;
                }
                else
                {
                    alert.Refresh(details.Title, details.Description, evaluatedAtUtc);
                }
            }
            else if (alert.Status == EngagementAlertStatus.Open)
            {
                alert.Resolve(evaluatedAtUtc);
                resolvedAlertCount++;
            }
        }

        foreach (var (key, details) in desiredAlerts)
        {
            dbContext.EngagementAlerts.Add(new EngagementAlert(
                key.StudentId,
                courseId,
                key.RuleCode,
                details.Title,
                details.Description,
                evaluatedAtUtc));
            createdAlertCount++;
        }

        if (createdAlertCount + reopenedAlertCount + resolvedAlertCount > 0
            || existingAlerts.Any(alert => alert.Status == EngagementAlertStatus.Open))
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var openAlertCount = existingAlerts.Count(alert => alert.Status == EngagementAlertStatus.Open)
            + createdAlertCount;
        return new EngagementEvaluationOutcome(
            evaluatedAtUtc,
            createdAlertCount,
            reopenedAlertCount,
            resolvedAlertCount,
            openAlertCount);
    }
}
