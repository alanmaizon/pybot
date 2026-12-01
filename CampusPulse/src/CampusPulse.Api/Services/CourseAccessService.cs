using System.Security.Claims;
using CampusPulse.Api.Data;
using CampusPulse.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusPulse.Api.Services;

public sealed class CourseAccessService(CampusPulseDbContext database, TimeProvider timeProvider)
    : ICourseAccessService
{
    public async Task<bool> CanAccessCourseAsync(
        Guid courseId,
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        if (user.IsInRole("Administrator"))
        {
            return true;
        }

        var staffSubject = user.FindFirst("sub")?.Value;
        return !string.IsNullOrWhiteSpace(staffSubject)
            && await database.CourseStaffAssignments.AnyAsync(
                assignment => assignment.CourseId == courseId && assignment.StaffSubject == staffSubject,
                cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetAccessibleCourseIdsAsync(
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        if (user.IsInRole("Administrator"))
        {
            return await database.Courses
                .AsNoTracking()
                .Select(course => course.Id)
                .ToArrayAsync(cancellationToken);
        }

        var staffSubject = user.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(staffSubject))
        {
            return [];
        }

        return await database.CourseStaffAssignments
            .AsNoTracking()
            .Where(assignment => assignment.StaffSubject == staffSubject)
            .Select(assignment => assignment.CourseId)
            .ToArrayAsync(cancellationToken);
    }

    public Task<Guid?> GetCourseIdForAlertAsync(Guid alertId, CancellationToken cancellationToken) =>
        database.EngagementAlerts
            .AsNoTracking()
            .Where(alert => alert.Id == alertId)
            .Select(alert => (Guid?)alert.CourseId)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Guid?> GetCourseIdForSupportCaseAsync(
        Guid supportCaseId,
        CancellationToken cancellationToken) =>
        database.SupportCases
            .AsNoTracking()
            .Where(supportCase => supportCase.Id == supportCaseId)
            .Select(supportCase => (Guid?)supportCase.Alert.CourseId)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> AssignStaffAsync(
        Guid courseId,
        string staffSubject,
        CancellationToken cancellationToken)
    {
        if (!await database.Courses.AnyAsync(course => course.Id == courseId, cancellationToken))
        {
            return false;
        }

        var assignmentExists = await database.CourseStaffAssignments.AnyAsync(
            assignment => assignment.CourseId == courseId && assignment.StaffSubject == staffSubject,
            cancellationToken);
        if (!assignmentExists)
        {
            database.CourseStaffAssignments.Add(new CourseStaffAssignment(
                courseId,
                staffSubject,
                timeProvider.GetUtcNow()));
            await database.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task<bool> RemoveStaffAsync(
        Guid courseId,
        string staffSubject,
        CancellationToken cancellationToken)
    {
        if (!await database.Courses.AnyAsync(course => course.Id == courseId, cancellationToken))
        {
            return false;
        }

        var assignment = await database.CourseStaffAssignments.SingleOrDefaultAsync(
            item => item.CourseId == courseId && item.StaffSubject == staffSubject,
            cancellationToken);
        if (assignment is not null)
        {
            database.CourseStaffAssignments.Remove(assignment);
            await database.SaveChangesAsync(cancellationToken);
        }

        return true;
    }
}
