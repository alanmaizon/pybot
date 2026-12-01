using CampusPulse.Api.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CampusPulse.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("health")]
public sealed class HealthController(HealthCheckService healthCheckService) : ControllerBase
{
    [HttpGet("live")]
    [EndpointSummary("Check API liveness")]
    [EndpointDescription("Returns healthy while the API process can handle requests.")]
    [ProducesResponseType(typeof(LivenessResponse), StatusCodes.Status200OK)]
    public ActionResult<LivenessResponse> GetLiveness() => Ok(new LivenessResponse("Healthy"));

    [HttpGet("ready")]
    [EndpointSummary("Check API readiness")]
    [EndpointDescription("Checks whether required API dependencies, including the database, are available.")]
    [ProducesResponseType(typeof(ReadinessResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ReadinessResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ReadinessResponse>> GetReadiness(CancellationToken cancellationToken)
    {
        var report = await healthCheckService.CheckHealthAsync(
            registration => registration.Tags.Contains("ready"),
            cancellationToken);
        var checks = report.Entries.ToDictionary(
            entry => entry.Key,
            entry => entry.Value.Status.ToString());
        var response = new ReadinessResponse(report.Status.ToString(), checks);

        return report.Status == HealthStatus.Healthy
            ? Ok(response)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, response);
    }
}
