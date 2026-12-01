using CampusPulse.Api.Contracts;
using CampusPulse.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CampusPulse.Api.Controllers;

[ApiController]
[Route("api/courses/{courseId:guid}/alerts")]
public sealed class AlertsController(
    ICampusPulseStore store,
    ICourseAccessService courseAccess) : ControllerBase
{
    /// <summary>Returns course alert counts grouped by rule and status.</summary>
    /// <param name="courseId">The course whose alert summary is requested.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>Aggregate counts without student-level alert details.</returns>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(EngagementAlertSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EngagementAlertSummaryResponse>> GetSummaryForCourse(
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

        var counts = await store.GetCourseAlertSummaryAsync(courseId, cancellationToken);
        return Ok(new EngagementAlertSummaryResponse(counts.Select(count =>
            new EngagementAlertCountResponse(
                count.RuleCode,
                count.Status.ToString(),
                count.Count)).ToArray()));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<EngagementAlertResponse>>> GetForCourse(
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

        var alerts = await store.GetCourseAlertsAsync(courseId, cancellationToken);
        return Ok(alerts.Select(alert => new EngagementAlertResponse(
            alert.Id,
            alert.StudentId,
            alert.CourseId,
            alert.RuleCode,
            alert.Title,
            alert.Description,
            alert.Status.ToString(),
            alert.TriggeredAtUtc,
            alert.LastEvaluatedAtUtc,
            alert.SupportCase?.Id)).ToArray());
    }
}
