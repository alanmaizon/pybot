using CampusPulse.Api.Contracts;
using CampusPulse.Api.Models;
using CampusPulse.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CampusPulse.Api.Controllers;

[ApiController]
[Route("api/courses/{courseId:guid}/attendance")]
public sealed class AttendanceController(
    ICampusPulseStore store,
    ICourseAccessService courseAccess) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<AttendanceResponse>>> GetForCourse(
        Guid courseId,
        CancellationToken cancellationToken)
    {
        if (!await courseAccess.CanAccessCourseAsync(courseId, User, cancellationToken))
        {
            return NotFound();
        }

        if (await store.GetCourseAsync(courseId, cancellationToken) is null)
        {
            return NotFound();
        }

        var records = await store.GetCourseAttendanceAsync(courseId, cancellationToken);
        return Ok(records.Select(ToResponse).ToArray());
    }

    [HttpPost]
    public async Task<ActionResult<AttendanceResponse>> Create(
        Guid courseId,
        CreateAttendanceRequest request,
        CancellationToken cancellationToken)
    {
        if (!await courseAccess.CanAccessCourseAsync(courseId, User, cancellationToken))
        {
            return NotFound();
        }

        if (!Enum.TryParse<AttendanceStatus>(request.Status, ignoreCase: true, out var status))
        {
            ModelState.AddModelError(nameof(request.Status), "Status must be Present, Absent, Late, or Excused.");
            return ValidationProblem(ModelState);
        }

        var studentId = request.StudentId!.Value;
        var sessionDate = request.SessionDate!.Value;
        var result = await store.AddAttendanceAsync(studentId, courseId, sessionDate, status, cancellationToken);
        return result.Result switch
        {
            AttendanceCreateResult.Created when result.Record is not null => CreatedAtAction(
                nameof(GetForCourse), new { courseId }, ToResponse(result.Record)),
            AttendanceCreateResult.StudentNotFound => NotFound("Student was not found."),
            AttendanceCreateResult.CourseNotFound => NotFound("Course was not found."),
            AttendanceCreateResult.StudentNotEnrolled => Conflict("Student is not enrolled in this course."),
            AttendanceCreateResult.Duplicate => Conflict("Attendance has already been recorded for this student and session."),
            _ => throw new InvalidOperationException($"Unexpected attendance result: {result.Result}.")
        };
    }

    private static AttendanceResponse ToResponse(AttendanceRecord record) =>
        new(record.Id, record.StudentId, record.CourseId, record.SessionDate, record.Status.ToString(), record.RecordedAtUtc);
}
