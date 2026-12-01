using CampusPulse.Api.Contracts;
using CampusPulse.Api.Models;
using CampusPulse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusPulse.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class SupportCasesController(
    ICampusPulseStore store,
    ICourseAccessService courseAccess) : ControllerBase
{
    [HttpPost("alerts/{alertId:guid}/support-cases")]
    public async Task<ActionResult<SupportCaseResponse>> Create(
        Guid alertId,
        CreateSupportCaseRequest request,
        CancellationToken cancellationToken)
    {
        var courseId = await courseAccess.GetCourseIdForAlertAsync(alertId, cancellationToken);
        if (courseId is null
            || !await courseAccess.CanAccessCourseAsync(courseId.Value, User, cancellationToken))
        {
            return NotFound("Alert was not found.");
        }

        var outcome = await store.CreateSupportCaseAsync(alertId, request.Summary, cancellationToken);
        return outcome.Status switch
        {
            SupportCaseOperationStatus.Created when outcome.SupportCase is not null =>
                CreatedAtAction(nameof(GetById), new { id = outcome.SupportCase.Id }, ToResponse(outcome.SupportCase)),
            SupportCaseOperationStatus.AlertNotFound => NotFound("Alert was not found."),
            SupportCaseOperationStatus.AlertResolved => Conflict("A support case can only be opened for an active alert."),
            SupportCaseOperationStatus.AlreadyExists => Conflict("A support case already exists for this alert."),
            _ => throw new InvalidOperationException($"Unexpected support case result: {outcome.Status}.")
        };
    }

    [HttpGet("courses/{courseId:guid}/support-cases")]
    public async Task<ActionResult<IReadOnlyCollection<SupportCaseResponse>>> GetForCourse(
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

        var cases = await store.GetCourseSupportCasesAsync(courseId, cancellationToken);
        return Ok(cases.Select(ToResponse).ToArray());
    }

    [HttpGet("support-cases/{id:guid}")]
    public async Task<ActionResult<SupportCaseResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var courseId = await courseAccess.GetCourseIdForSupportCaseAsync(id, cancellationToken);
        if (courseId is null
            || !await courseAccess.CanAccessCourseAsync(courseId.Value, User, cancellationToken))
        {
            return NotFound();
        }

        var supportCase = await store.GetSupportCaseAsync(id, cancellationToken);
        return supportCase is null ? NotFound() : Ok(ToResponse(supportCase));
    }

    [HttpPost("support-cases/{id:guid}/actions")]
    [Authorize(Policy = "CampusStaffWithSubject")]
    public async Task<ActionResult<SupportCaseResponse>> AddAction(
        Guid id,
        AddSupportActionRequest request,
        CancellationToken cancellationToken)
    {
        var courseId = await courseAccess.GetCourseIdForSupportCaseAsync(id, cancellationToken);
        if (courseId is null
            || !await courseAccess.CanAccessCourseAsync(courseId.Value, User, cancellationToken))
        {
            return NotFound();
        }

        var adviserSubject = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(adviserSubject))
        {
            return Forbid();
        }

        var outcome = await store.AddSupportActionAsync(id, request.Note, adviserSubject, cancellationToken);
        return outcome.Status switch
        {
            SupportCaseOperationStatus.Updated when outcome.SupportCase is not null =>
                Ok(ToResponse(outcome.SupportCase)),
            SupportCaseOperationStatus.CaseNotFound => NotFound("Support case was not found."),
            SupportCaseOperationStatus.CaseClosed => Conflict("A closed support case cannot be updated."),
            _ => throw new InvalidOperationException($"Unexpected support action result: {outcome.Status}.")
        };
    }

    [HttpPatch("support-cases/{id:guid}/status")]
    public async Task<ActionResult<SupportCaseResponse>> UpdateStatus(
        Guid id,
        UpdateSupportCaseStatusRequest request,
        CancellationToken cancellationToken)
    {
        var courseId = await courseAccess.GetCourseIdForSupportCaseAsync(id, cancellationToken);
        if (courseId is null
            || !await courseAccess.CanAccessCourseAsync(courseId.Value, User, cancellationToken))
        {
            return NotFound();
        }

        if (!Enum.TryParse<SupportCaseStatus>(request.Status, ignoreCase: true, out var status))
        {
            ModelState.AddModelError(nameof(request.Status), "Status must be Open, InProgress, or Closed.");
            return ValidationProblem(ModelState);
        }

        var outcome = await store.UpdateSupportCaseStatusAsync(id, status, cancellationToken);
        return outcome.Status switch
        {
            SupportCaseOperationStatus.Updated when outcome.SupportCase is not null =>
                Ok(ToResponse(outcome.SupportCase)),
            SupportCaseOperationStatus.CaseNotFound => NotFound("Support case was not found."),
            SupportCaseOperationStatus.CaseClosed => Conflict("A closed support case cannot be reopened."),
            _ => throw new InvalidOperationException($"Unexpected support case status result: {outcome.Status}.")
        };
    }

    private static SupportCaseResponse ToResponse(SupportCase supportCase) =>
        new(
            supportCase.Id,
            supportCase.AlertId,
            supportCase.Alert.StudentId,
            supportCase.Alert.CourseId,
            supportCase.Summary,
            supportCase.Status.ToString(),
            supportCase.CreatedAtUtc,
            supportCase.UpdatedAtUtc,
            supportCase.Actions
                .OrderBy(action => action.RecordedAtUtc)
                .Select(action => new SupportActionResponse(
                    action.Id,
                    action.Note,
                    action.RecordedAtUtc,
                    action.RecordedBySubject))
                .ToArray());
}
