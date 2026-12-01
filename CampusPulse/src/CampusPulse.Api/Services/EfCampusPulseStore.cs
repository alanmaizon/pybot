using CampusPulse.Api.Data;
using CampusPulse.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusPulse.Api.Services;

public sealed class EfCampusPulseStore(CampusPulseDbContext dbContext, TimeProvider timeProvider) : ICampusPulseStore
{
    public async Task<IReadOnlyCollection<Student>> GetStudentsAsync(CancellationToken cancellationToken) =>
        await dbContext.Students
            .AsNoTracking()
            .OrderBy(student => student.StudentNumber)
            .ToArrayAsync(cancellationToken);

    public Task<Student?> GetStudentAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Students.AsNoTracking().SingleOrDefaultAsync(student => student.Id == id, cancellationToken);

    public async Task<Student?> TryAddStudentAsync(
        string studentNumber,
        string firstName,
        string lastName,
        CancellationToken cancellationToken)
    {
        var student = new Student(studentNumber, firstName, lastName);
        dbContext.Students.Add(student);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return student;
        }
        catch (DbUpdateException)
        {
            dbContext.Entry(student).State = EntityState.Detached;
            if (await dbContext.Students.AnyAsync(
                existing => existing.StudentNumberKey == student.StudentNumberKey,
                cancellationToken))
            {
                return null;
            }

            throw;
        }
    }

    public async Task<IReadOnlyCollection<Course>> GetCoursesAsync(CancellationToken cancellationToken) =>
        await dbContext.Courses
            .AsNoTracking()
            .OrderBy(course => course.Code)
            .ToArrayAsync(cancellationToken);

    public Task<Course?> GetCourseAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Courses.AsNoTracking().SingleOrDefaultAsync(course => course.Id == id, cancellationToken);

    public async Task<Course?> TryAddCourseAsync(string code, string title, CancellationToken cancellationToken)
    {
        var course = new Course(code, title);
        dbContext.Courses.Add(course);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return course;
        }
        catch (DbUpdateException)
        {
            dbContext.Entry(course).State = EntityState.Detached;
            if (await dbContext.Courses.AnyAsync(
                existing => existing.CodeKey == course.CodeKey,
                cancellationToken))
            {
                return null;
            }

            throw;
        }
    }

    public async Task<IReadOnlyCollection<Student>> GetCourseStudentsAsync(
        Guid courseId,
        CancellationToken cancellationToken) =>
        await dbContext.Enrollments
            .Where(enrollment => enrollment.CourseId == courseId)
            .Select(enrollment => enrollment.Student)
            .AsNoTracking()
            .OrderBy(student => student.StudentNumber)
            .ToArrayAsync(cancellationToken);

    public async Task<EnrollmentResult> EnrollStudentAsync(
        Guid studentId,
        Guid courseId,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Students.AnyAsync(student => student.Id == studentId, cancellationToken))
        {
            return EnrollmentResult.StudentNotFound;
        }

        if (!await dbContext.Courses.AnyAsync(course => course.Id == courseId, cancellationToken))
        {
            return EnrollmentResult.CourseNotFound;
        }

        var enrollment = new Enrollment(studentId, courseId, timeProvider.GetUtcNow());
        dbContext.Enrollments.Add(enrollment);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return EnrollmentResult.Created;
        }
        catch (DbUpdateException)
        {
            dbContext.Entry(enrollment).State = EntityState.Detached;
            if (await dbContext.Enrollments.AnyAsync(
                existing => existing.StudentId == studentId && existing.CourseId == courseId,
                cancellationToken))
            {
                return EnrollmentResult.AlreadyEnrolled;
            }

            throw;
        }
    }

    public async Task<IReadOnlyCollection<AttendanceRecord>> GetCourseAttendanceAsync(
        Guid courseId,
        CancellationToken cancellationToken) =>
        await dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(record => record.CourseId == courseId)
            .OrderByDescending(record => record.SessionDate)
            .ThenBy(record => record.StudentId)
            .ToArrayAsync(cancellationToken);

    public async Task<AttendanceCreateOutcome> AddAttendanceAsync(
        Guid studentId,
        Guid courseId,
        DateOnly sessionDate,
        AttendanceStatus status,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Students.AnyAsync(student => student.Id == studentId, cancellationToken))
        {
            return new AttendanceCreateOutcome(AttendanceCreateResult.StudentNotFound);
        }

        if (!await dbContext.Courses.AnyAsync(course => course.Id == courseId, cancellationToken))
        {
            return new AttendanceCreateOutcome(AttendanceCreateResult.CourseNotFound);
        }

        if (!await dbContext.Enrollments.AnyAsync(
            enrollment => enrollment.StudentId == studentId && enrollment.CourseId == courseId,
            cancellationToken))
        {
            return new AttendanceCreateOutcome(AttendanceCreateResult.StudentNotEnrolled);
        }

        var record = new AttendanceRecord(studentId, courseId, sessionDate, status);
        dbContext.AttendanceRecords.Add(record);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return new AttendanceCreateOutcome(AttendanceCreateResult.Created, record);
        }
        catch (DbUpdateException)
        {
            dbContext.Entry(record).State = EntityState.Detached;
            if (await dbContext.AttendanceRecords.AnyAsync(
                existing => existing.StudentId == studentId
                    && existing.CourseId == courseId
                    && existing.SessionDate == sessionDate,
                cancellationToken))
            {
                return new AttendanceCreateOutcome(AttendanceCreateResult.Duplicate);
            }

            throw;
        }
    }

    public async Task<IReadOnlyCollection<LearningActivity>> GetCourseActivitiesAsync(
        Guid courseId,
        CancellationToken cancellationToken) =>
        await dbContext.LearningActivities
            .AsNoTracking()
            .Where(activity => activity.CourseId == courseId)
            .ToArrayAsync(cancellationToken);

    public async Task<CanvasActivityImportOutcome> ImportCanvasSimulationAsync(
        Guid courseId,
        IReadOnlyCollection<CanvasActivityImportItem> items,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Courses.AnyAsync(course => course.Id == courseId, cancellationToken))
        {
            return new CanvasActivityImportOutcome(CanvasActivityImportStatus.CourseNotFound);
        }

        var requestedStudentIds = items.Select(item => item.StudentId).Distinct().ToArray();
        var enrolledStudentIds = await dbContext.Enrollments
            .Where(enrollment => enrollment.CourseId == courseId && requestedStudentIds.Contains(enrollment.StudentId))
            .Select(enrollment => enrollment.StudentId)
            .ToArrayAsync(cancellationToken);
        var enrolledStudents = enrolledStudentIds.ToHashSet();
        var unenrolledStudentId = requestedStudentIds
            .Where(studentId => !enrolledStudents.Contains(studentId))
            .Select(studentId => (Guid?)studentId)
            .FirstOrDefault();
        if (unenrolledStudentId.HasValue)
        {
            return new CanvasActivityImportOutcome(
                CanvasActivityImportStatus.StudentNotEnrolled,
                StudentId: unenrolledStudentId.Value);
        }

        var seenExternalIds = new HashSet<string>(StringComparer.Ordinal);
        var existingExternalIds = await dbContext.LearningActivities
            .Where(activity => activity.CourseId == courseId)
            .Select(activity => activity.ExternalEventId)
            .ToArrayAsync(cancellationToken);
        var knownExternalIds = existingExternalIds.ToHashSet(StringComparer.Ordinal);
        var imported = new List<LearningActivity>();
        var skippedCount = 0;

        foreach (var item in items)
        {
            var externalEventId = item.ExternalEventId.Trim();
            if (!seenExternalIds.Add(externalEventId) || knownExternalIds.Contains(externalEventId))
            {
                skippedCount++;
                continue;
            }

            imported.Add(new LearningActivity(
                item.StudentId,
                courseId,
                externalEventId,
                item.ActivityType,
                item.ResourceTitle,
                item.OccurredAtUtc));
        }

        if (imported.Count > 0)
        {
            dbContext.LearningActivities.AddRange(imported);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new CanvasActivityImportOutcome(
            CanvasActivityImportStatus.Imported,
            ImportedCount: imported.Count,
            SkippedCount: skippedCount);
    }

    public async Task<IReadOnlyCollection<EngagementAlert>> GetCourseAlertsAsync(
        Guid courseId,
        CancellationToken cancellationToken) =>
        await dbContext.EngagementAlerts
            .AsNoTracking()
            .Include(alert => alert.SupportCase)
            .Where(alert => alert.CourseId == courseId)
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<EngagementAlertGroupCount>> GetCourseAlertSummaryAsync(
        Guid courseId,
        CancellationToken cancellationToken) =>
        await dbContext.EngagementAlerts
            .AsNoTracking()
            .Where(alert => alert.CourseId == courseId)
            .GroupBy(alert => new { alert.RuleCode, alert.Status })
            .OrderBy(group => group.Key.RuleCode)
            .ThenBy(group => group.Key.Status)
            .Select(group => new EngagementAlertGroupCount(
                group.Key.RuleCode,
                group.Key.Status,
                group.Count()))
            .ToArrayAsync(cancellationToken);

    public async Task<SupportCaseOperationOutcome> CreateSupportCaseAsync(
        Guid alertId,
        string summary,
        CancellationToken cancellationToken)
    {
        var alert = await dbContext.EngagementAlerts
            .Include(existing => existing.SupportCase)
            .SingleOrDefaultAsync(existing => existing.Id == alertId, cancellationToken);
        if (alert is null)
        {
            return new SupportCaseOperationOutcome(SupportCaseOperationStatus.AlertNotFound);
        }

        if (alert.Status != EngagementAlertStatus.Open)
        {
            return new SupportCaseOperationOutcome(SupportCaseOperationStatus.AlertResolved);
        }

        if (alert.SupportCase is not null)
        {
            return new SupportCaseOperationOutcome(SupportCaseOperationStatus.AlreadyExists);
        }

        var supportCase = new SupportCase(alert, summary, timeProvider.GetUtcNow());
        dbContext.SupportCases.Add(supportCase);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return new SupportCaseOperationOutcome(SupportCaseOperationStatus.Created, supportCase);
        }
        catch (DbUpdateException)
        {
            dbContext.Entry(supportCase).State = EntityState.Detached;
            if (await dbContext.SupportCases.AnyAsync(
                existing => existing.AlertId == alertId,
                cancellationToken))
            {
                return new SupportCaseOperationOutcome(SupportCaseOperationStatus.AlreadyExists);
            }

            throw;
        }
    }

    public async Task<IReadOnlyCollection<SupportCase>> GetCourseSupportCasesAsync(
        Guid courseId,
        CancellationToken cancellationToken) =>
        await SupportCaseQuery()
            .Where(supportCase => supportCase.Alert.CourseId == courseId)
            .ToArrayAsync(cancellationToken);

    public Task<SupportCase?> GetSupportCaseAsync(Guid id, CancellationToken cancellationToken) =>
        SupportCaseQuery().SingleOrDefaultAsync(supportCase => supportCase.Id == id, cancellationToken);

    public async Task<SupportCaseOperationOutcome> AddSupportActionAsync(
        Guid supportCaseId,
        string note,
        string recordedBySubject,
        CancellationToken cancellationToken)
    {
        var supportCase = await SupportCaseQuery()
            .SingleOrDefaultAsync(existing => existing.Id == supportCaseId, cancellationToken);
        if (supportCase is null)
        {
            return new SupportCaseOperationOutcome(SupportCaseOperationStatus.CaseNotFound);
        }

        if (supportCase.Status == SupportCaseStatus.Closed)
        {
            return new SupportCaseOperationOutcome(SupportCaseOperationStatus.CaseClosed);
        }

        var action = supportCase.AddAction(note, recordedBySubject, timeProvider.GetUtcNow());
        dbContext.SupportActions.Add(action);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new SupportCaseOperationOutcome(SupportCaseOperationStatus.Updated, supportCase);
    }

    public async Task<SupportCaseOperationOutcome> UpdateSupportCaseStatusAsync(
        Guid supportCaseId,
        SupportCaseStatus status,
        CancellationToken cancellationToken)
    {
        var supportCase = await SupportCaseQuery()
            .SingleOrDefaultAsync(existing => existing.Id == supportCaseId, cancellationToken);
        if (supportCase is null)
        {
            return new SupportCaseOperationOutcome(SupportCaseOperationStatus.CaseNotFound);
        }

        if (!supportCase.ChangeStatus(status, timeProvider.GetUtcNow()))
        {
            return new SupportCaseOperationOutcome(SupportCaseOperationStatus.CaseClosed);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new SupportCaseOperationOutcome(SupportCaseOperationStatus.Updated, supportCase);
    }

    private IQueryable<SupportCase> SupportCaseQuery() =>
        dbContext.SupportCases
            .Include(supportCase => supportCase.Alert)
            .Include(supportCase => supportCase.Actions);
}
