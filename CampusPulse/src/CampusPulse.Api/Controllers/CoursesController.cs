using CampusPulse.Api.Contracts;
using CampusPulse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusPulse.Api.Controllers;

[ApiController]
[Route("api/courses")]
public sealed class CoursesController(
    ICampusPulseStore store,
    ICourseAccessService courseAccess) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<CourseResponse>>> GetAll(
        CancellationToken cancellationToken)
    {
        var accessibleCourseIds = (await courseAccess.GetAccessibleCourseIdsAsync(User, cancellationToken))
            .ToHashSet();
        var courses = await store.GetCoursesAsync(cancellationToken);
        return Ok(courses
            .Where(course => accessibleCourseIds.Contains(course.Id))
            .Select(ToResponse)
            .ToArray());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CourseResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        if (!await courseAccess.CanAccessCourseAsync(id, User, cancellationToken))
        {
            return NotFound();
        }

        var course = await store.GetCourseAsync(id, cancellationToken);
        return course is null ? NotFound() : Ok(ToResponse(course));
    }

    [HttpPost]
    [Authorize(Policy = "CampusAdministrator")]
    public async Task<ActionResult<CourseResponse>> Create(
        CreateCourseRequest request,
        CancellationToken cancellationToken)
    {
        var course = await store.TryAddCourseAsync(request.Code, request.Title, cancellationToken);
        if (course is null)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A course with this code already exists.");
        }

        return CreatedAtAction(nameof(GetById), new { id = course.Id }, ToResponse(course));
    }

    [HttpGet("{id:guid}/students")]
    public async Task<ActionResult<IReadOnlyCollection<StudentResponse>>> GetStudents(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await courseAccess.CanAccessCourseAsync(id, User, cancellationToken))
        {
            return NotFound();
        }

        if (await store.GetCourseAsync(id, cancellationToken) is null)
        {
            return NotFound();
        }

        var students = await store.GetCourseStudentsAsync(id, cancellationToken);
        return Ok(students.Select(student =>
            new StudentResponse(student.Id, student.StudentNumber, student.FirstName, student.LastName)).ToArray());
    }

    [HttpPost("{courseId:guid}/students/{studentId:guid}")]
    public async Task<IActionResult> EnrollStudent(
        Guid courseId,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        if (!await courseAccess.CanAccessCourseAsync(courseId, User, cancellationToken))
        {
            return NotFound();
        }

        var result = await store.EnrollStudentAsync(studentId, courseId, cancellationToken);
        return result switch
        {
            EnrollmentResult.Created =>
                CreatedAtAction(nameof(GetStudents), new { id = courseId }, null),
            EnrollmentResult.StudentNotFound => NotFound("Student was not found."),
            EnrollmentResult.CourseNotFound => NotFound("Course was not found."),
            EnrollmentResult.AlreadyEnrolled => Conflict("Student is already enrolled in this course."),
            _ => throw new InvalidOperationException($"Unexpected enrollment result: {result}.")
        };
    }

    private static CourseResponse ToResponse(CampusPulse.Api.Models.Course course) =>
        new(course.Id, course.Code, course.Title);
}
