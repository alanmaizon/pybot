using CampusPulse.Api.Models;

namespace CampusPulse.Api.Services;

public interface ICampusPulseStore
{
    Task<IReadOnlyCollection<Student>> GetStudentsAsync(CancellationToken cancellationToken);
    Task<Student?> GetStudentAsync(Guid id, CancellationToken cancellationToken);
    Task<Student?> TryAddStudentAsync(
        string studentNumber,
        string firstName,
        string lastName,
        CancellationToken cancellationToken);
    Task<IReadOnlyCollection<Course>> GetCoursesAsync(CancellationToken cancellationToken);
    Task<Course?> GetCourseAsync(Guid id, CancellationToken cancellationToken);
    Task<Course?> TryAddCourseAsync(string code, string title, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<Student>> GetCourseStudentsAsync(Guid courseId, CancellationToken cancellationToken);
    Task<EnrollmentResult> EnrollStudentAsync(Guid studentId, Guid courseId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<AttendanceRecord>> GetCourseAttendanceAsync(
        Guid courseId,
        CancellationToken cancellationToken);
    Task<AttendanceCreateOutcome> AddAttendanceAsync(
        Guid studentId,
        Guid courseId,
        DateOnly sessionDate,
        AttendanceStatus status,
        CancellationToken cancellationToken);
    Task<IReadOnlyCollection<LearningActivity>> GetCourseActivitiesAsync(
        Guid courseId,
        CancellationToken cancellationToken);
    Task<CanvasActivityImportOutcome> ImportCanvasSimulationAsync(
        Guid courseId,
        IReadOnlyCollection<CanvasActivityImportItem> items,
        CancellationToken cancellationToken);
    Task<IReadOnlyCollection<EngagementAlert>> GetCourseAlertsAsync(
        Guid courseId,
        CancellationToken cancellationToken);
    Task<IReadOnlyCollection<EngagementAlertGroupCount>> GetCourseAlertSummaryAsync(
        Guid courseId,
        CancellationToken cancellationToken);
    Task<SupportCaseOperationOutcome> CreateSupportCaseAsync(
        Guid alertId,
        string summary,
        CancellationToken cancellationToken);
    Task<IReadOnlyCollection<SupportCase>> GetCourseSupportCasesAsync(
        Guid courseId,
        CancellationToken cancellationToken);
    Task<SupportCase?> GetSupportCaseAsync(Guid id, CancellationToken cancellationToken);
    Task<SupportCaseOperationOutcome> AddSupportActionAsync(
        Guid supportCaseId,
        string note,
        string recordedBySubject,
        CancellationToken cancellationToken);
    Task<SupportCaseOperationOutcome> UpdateSupportCaseStatusAsync(
        Guid supportCaseId,
        SupportCaseStatus status,
        CancellationToken cancellationToken);
}

public enum EnrollmentResult
{
    Created,
    StudentNotFound,
    CourseNotFound,
    AlreadyEnrolled
}

public enum AttendanceCreateResult
{
    Created,
    StudentNotFound,
    CourseNotFound,
    StudentNotEnrolled,
    Duplicate
}

public sealed record AttendanceCreateOutcome(AttendanceCreateResult Result, AttendanceRecord? Record = null);

public sealed record CanvasActivityImportItem(
    Guid StudentId,
    string ExternalEventId,
    string ActivityType,
    string? ResourceTitle,
    DateTimeOffset OccurredAtUtc);

public enum CanvasActivityImportStatus
{
    Imported,
    CourseNotFound,
    StudentNotEnrolled
}

public sealed record CanvasActivityImportOutcome(
    CanvasActivityImportStatus Status,
    int ImportedCount = 0,
    int SkippedCount = 0,
    Guid? StudentId = null);

public enum SupportCaseOperationStatus
{
    Created,
    AlertNotFound,
    AlertResolved,
    AlreadyExists,
    Updated,
    CaseNotFound,
    CaseClosed
}

public sealed record SupportCaseOperationOutcome(
    SupportCaseOperationStatus Status,
    SupportCase? SupportCase = null);

public sealed record EngagementAlertGroupCount(
    string RuleCode,
    EngagementAlertStatus Status,
    int Count);
