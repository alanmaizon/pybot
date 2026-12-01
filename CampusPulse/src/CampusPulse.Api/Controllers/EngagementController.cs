using CampusPulse.Api.Contracts;
using CampusPulse.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CampusPulse.Api.Controllers;

[ApiController]
[Route("api/courses/{courseId:guid}/engagement")]
public sealed class EngagementController(
    IEngagementEvaluationService evaluator,
    ICourseAccessService courseAccess) : ControllerBase
{
    [HttpPost("evaluate")]
    public async Task<ActionResult<EngagementEvaluationResponse>> Evaluate(
        Guid courseId,
        CancellationToken cancellationToken)
    {
        if (!await courseAccess.CanAccessCourseAsync(courseId, User, cancellationToken))
        {
            return NotFound();
        }

        var outcome = await evaluator.EvaluateCourseAsync(courseId, cancellationToken);
        if (outcome is null)
        {
            return NotFound("Course was not found.");
        }

        return Ok(new EngagementEvaluationResponse(
            outcome.EvaluatedAtUtc,
            outcome.CreatedAlertCount,
            outcome.ReopenedAlertCount,
            outcome.ResolvedAlertCount,
            outcome.OpenAlertCount));
    }
}
