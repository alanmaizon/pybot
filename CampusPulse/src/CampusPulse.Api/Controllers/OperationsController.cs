using CampusPulse.Api.Contracts;
using CampusPulse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusPulse.Api.Controllers;

[ApiController]
[Route("api/operations")]
public sealed class OperationsController(IEngagementEvaluationRunState runState) : ControllerBase
{
    [HttpGet("engagement-evaluation")]
    [Authorize(Policy = "CampusAdministrator")]
    [EndpointSummary("Get scheduled engagement evaluation status")]
    [EndpointDescription("Returns the latest scheduled engagement evaluation status without exposing exception details.")]
    [ProducesResponseType(typeof(EngagementEvaluationStatusResponse), StatusCodes.Status200OK)]
    public ActionResult<EngagementEvaluationStatusResponse> GetEngagementEvaluationStatus()
    {
        var snapshot = runState.GetSnapshot();
        return Ok(new EngagementEvaluationStatusResponse(
            snapshot.LastRunStatus,
            snapshot.LastRunAtUtc,
            snapshot.LastSuccessfulRunAtUtc,
            snapshot.LastErrorAtUtc,
            snapshot.LastFailedCourseCount,
            snapshot.LastCourseCount));
    }
}
