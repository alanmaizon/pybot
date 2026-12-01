using CampusPulse.Api.Contracts;
using CampusPulse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusPulse.Api.Controllers;

[ApiController]
[Route("api/students")]
[Authorize(Policy = "CampusAdministrator")]
public sealed class StudentsController(ICampusPulseStore store) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<StudentResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok((await store.GetStudentsAsync(cancellationToken)).Select(ToResponse).ToArray());

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StudentResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var student = await store.GetStudentAsync(id, cancellationToken);
        return student is null ? NotFound() : Ok(ToResponse(student));
    }

    [HttpPost]
    public async Task<ActionResult<StudentResponse>> Create(
        CreateStudentRequest request,
        CancellationToken cancellationToken)
    {
        var student = await store.TryAddStudentAsync(
            request.StudentNumber,
            request.FirstName,
            request.LastName,
            cancellationToken);
        if (student is null)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A student with this student number already exists.");
        }

        return CreatedAtAction(nameof(GetById), new { id = student.Id }, ToResponse(student));
    }

    private static StudentResponse ToResponse(CampusPulse.Api.Models.Student student) =>
        new(student.Id, student.StudentNumber, student.FirstName, student.LastName);
}
