using CampusPulse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusPulse.Api.Controllers;

[ApiController]
[Route("api/courses/{courseId:guid}/staff-assignments")]
[Authorize(Policy = "CampusAdministrator")]
public sealed class CourseStaffAssignmentsController(ICourseAccessService courseAccess) : ControllerBase
{
    [HttpPut("{staffSubject}")]
    public async Task<IActionResult> Assign(
        Guid courseId,
        string staffSubject,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(staffSubject) || staffSubject.Length > 256)
        {
            ModelState.AddModelError(nameof(staffSubject), "Staff subject must be between 1 and 256 characters.");
            return ValidationProblem(ModelState);
        }

        return await courseAccess.AssignStaffAsync(courseId, staffSubject, cancellationToken)
            ? NoContent()
            : NotFound("Course was not found.");
    }

    [HttpDelete("{staffSubject}")]
    public async Task<IActionResult> Remove(
        Guid courseId,
        string staffSubject,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(staffSubject) || staffSubject.Length > 256)
        {
            ModelState.AddModelError(nameof(staffSubject), "Staff subject must be between 1 and 256 characters.");
            return ValidationProblem(ModelState);
        }

        return await courseAccess.RemoveStaffAsync(courseId, staffSubject, cancellationToken)
            ? NoContent()
            : NotFound("Course was not found.");
    }
}
