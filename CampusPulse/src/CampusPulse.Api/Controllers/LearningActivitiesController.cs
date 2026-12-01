using CampusPulse.Api.Contracts;
using CampusPulse.Api.Models;
using CampusPulse.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CampusPulse.Api.Controllers;

[ApiController]
[Route("api/courses/{courseId:guid}/activities")]
public sealed class LearningActivitiesController(
    ICampusPulseStore store,
    ICourseAccessService courseAccess) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<LearningActivityResponse>>> GetForCourse(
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

        var activities = await store.GetCourseActivitiesAsync(courseId, cancellationToken);
        return Ok(activities.Select(ToResponse).ToArray());
    }

    [HttpPost("import/simulated-canvas")]
    public async Task<ActionResult<SimulatedCanvasImportResponse>> ImportSimulatedCanvas(
        Guid courseId,
        SimulatedCanvasImportRequest request,
        CancellationToken cancellationToken)
    {
        if (!await courseAccess.CanAccessCourseAsync(courseId, User, cancellationToken))
        {
            return NotFound();
        }

        var items = request.Events.Select(activity => new CanvasActivityImportItem(
            activity.StudentId!.Value,
            activity.ExternalEventId,
            activity.ActivityType,
            activity.ResourceTitle,
            activity.OccurredAtUtc!.Value)).ToArray();

        var result = await store.ImportCanvasSimulationAsync(courseId, items, cancellationToken);
        return result.Status switch
        {
            CanvasActivityImportStatus.Imported => Ok(new SimulatedCanvasImportResponse(
                LearningActivity.SimulatedCanvasSource,
                result.ImportedCount,
                result.SkippedCount)),
            CanvasActivityImportStatus.CourseNotFound => NotFound("Course was not found."),
            CanvasActivityImportStatus.StudentNotEnrolled => Conflict(
                $"Student {result.StudentId} is not enrolled in this course; no activities were imported."),
            _ => throw new InvalidOperationException($"Unexpected import status: {result.Status}.")
        };
    }

    private static LearningActivityResponse ToResponse(LearningActivity activity) =>
        new(
            activity.Id,
            activity.StudentId,
            activity.CourseId,
            activity.ExternalEventId,
            activity.ActivityType,
            activity.ResourceTitle,
            new DateTimeOffset(activity.OccurredAtUtc, TimeSpan.Zero),
            activity.ImportedAtUtc,
            activity.Source);
}
